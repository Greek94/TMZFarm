namespace MainCore.Features.StartFarmList
{
    public static class Parser
    {
        public record struct RawFarmDto(int FarmId, string Name);

        public static async Task<List<FarmDto>> GetFarmInfo(this IPage page)
        {
            var rawFarmsData = await page.EvaluateAsync<RawFarmDto[]>(@"() => {
                const elements = document.querySelectorAll('#rallyPointFarmList div.farmListHeader');

                return Array.from(elements).map(header => {
                    const dragEl = header.querySelector('div.dragAndDrop');
                    const nameEl = header.querySelector('div.farmListName div.name');

                    const farmIdAttr = dragEl ? dragEl.getAttribute('data-list') : null;
                    const parsedId = farmIdAttr ? parseInt(farmIdAttr, 10) : -1;
                    const farmId = isNaN(parsedId) ? -1 : parsedId;

                    const name = nameEl ? nameEl.innerText.trim() : '';

                    return {
                        FarmId: farmId,
                        Name: name
                    };
                });
            }") ?? throw new InvalidOperationException("Failed to retrieve or parse farm data from the page.");

            var extractedFarms = new List<FarmDto>(rawFarmsData.Length);
            foreach (var raw in rawFarmsData)
            {
                extractedFarms.Add(new FarmDto
                {
                    Id = new FarmId(raw.FarmId),
                    Name = raw.Name
                });
            }

            return extractedFarms;
        }

        public static ILocator GetStartButton(this IPage page, FarmId raidId)
        {
            var button = page.Locator($"#rallyPointFarmList div.farmListHeader:has(div[data-list='{raidId.Value}']) button.startFarmList");
            return button;
        }

        private static ILocator GetList(this IPage page, FarmId farmList)
            => page.Locator($"#rallyPointFarmList .farmListWrapper:has(div[data-list='{farmList.Value}'])");

        public static ILocator GetTargetRows(this IPage page, FarmId farmList) => page.GetList(farmList).Locator("tr.slot");

        /// <summary>Only there while the targets are hidden.</summary>
        public static ILocator GetExpandButton(this IPage page, FarmId farmList)
            => page.Locator($"#rallyPointFarmList .farmListWrapper:not(.expanded):has(div[data-list='{farmList.Value}']) a.expandCollapse");

        public static ILocator GetAllTargetsBox(this IPage page, FarmId farmList) => page.GetList(farmList).Locator("thead label:has(input[name='selectAll'])");

        private static ILocator GetTarget(this IPage page, FarmId farmList, int slotId) => page.GetList(farmList).Locator($"tr.slot:has(input[data-slot-id='{slotId}'])");

        public static ILocator GetTargetBox(this IPage page, FarmId farmList, int slotId) => page.GetTarget(farmList, slotId).Locator("td.selection label");

        public static ILocator GetTargetMenu(this IPage page, FarmId farmList, int slotId) => page.GetTarget(farmList, slotId).Locator("td.openContextMenu > a");

        public static ILocator GetSwitchOffButton(this IPage page) => page.Locator("#rallyPointFarmList .contextMenu button.deactivate");

        public static async Task<List<FarmTarget>> GetTargets(this IPage page, FarmId farmList)
        {
            var rows = await page.GetTargetRows(farmList).EvaluateAllAsync<RawTarget[]>("""
                rows => rows.map(row => {
                    const box = row.querySelector('td.selection input');
                    return {
                        SlotId: Number(box?.dataset.slotId ?? 0),
                        Name: row.querySelector('td.target')?.textContent.trim() ?? '',
                        IsActive: !row.classList.contains('disabled'),
                        IsChecked: box?.checked ?? false,
                        IsUnderWay: row.querySelector('td.state [class*="attack"]') !== null,
                        State: row.querySelector('td.lastRaid .lastRaidState')?.getAttribute('class') ?? '',
                        Report: row.querySelector('td.lastRaid a.lastRaidReport')?.getAttribute('href') ?? '',
                        Bounty: row.querySelector('td.lastRaid .lastRaidBounty .value')?.textContent ?? '',
                    };
                })
                """) ?? [];
            return [.. rows.Select(x => new FarmTarget(x.SlotId, x.Name, x.IsActive, x.IsChecked, x.IsUnderWay, HasLosses(x.State), x.Report, ReadBounty(x.Bounty)))];
        }

        /// <summary>The class is like "attack_won_withLosses_small"; "withoutLosses" is the good one.</summary>
        private static bool HasLosses(string state)
            => state.Contains("_withLosses", StringComparison.Ordinal) || state.Contains("_lost", StringComparison.Ordinal);

        private static int ReadBounty(string text)
            => int.TryParse(string.Concat(text.Where(char.IsAsciiDigit)), out var bounty) ? bounty : -1;

        private record struct RawTarget(int SlotId, string Name, bool IsActive, bool IsChecked, bool IsUnderWay, string State, string Report, string Bounty);

        public static ILocator GetStartAllButton(this IPage page)
        {
            var button = page.Locator("#rallyPointFarmList button.startAllFarmLists");
            return button;
        }
    }
}