using System.Diagnostics;

namespace MainCore.Features.AddFarm;

/// <summary>
/// Uses the map page like a player: the coordinate box, the mouse on the map and a click on a tile.
/// The game loads the tiles by itself, the reader only keeps what arrives.
/// </summary>
public sealed class MapReader : IDisposable
{
    private const int Timeout = 10_000;

    private readonly IChromeBrowser _browser;
    private readonly MapTiles _tiles;
    private readonly IPage _page;

    public MapReader(IChromeBrowser browser, MapTiles tiles)
    {
        _browser = browser;
        _tiles = tiles;
        _page = browser.CurrentPage;
        _page.Response += Read;
    }

    public void Dispose() => _page.Response -= Read;

    private async void Read(object? sender, IResponse response)
    {
        if (!response.Url.Contains("/map/position", StringComparison.Ordinal)) return;
        try { _tiles.Add(await response.TextAsync()); }
        catch (Exception ex) when (ex is PlaywrightException or System.Text.Json.JsonException) { /* seen as a block that did not arrive */ }
    }

    public async Task<Result> Open()
    {
        var result = await _browser.Click(_page.GetMapButton());
        if (result.IsFailed) return result;
        return await _browser.Wait(_page.GetMapSubmit());
    }

    /// <summary>Resting the mouse on the map makes the game load the 11 x 9 tiles around it.</summary>
    /// <exception cref="TimeoutException">The game sent nothing.</exception>
    public async Task ReadBlock(int x, int y, CancellationToken cancellationToken)
    {
        await Show(x, y);
        await _page.GetMap().HoverAsync(new() { Timeout = Timeout });
        var watch = Stopwatch.StartNew();
        // An earlier answer may have shown a part of the block already, so give the rest a moment
        while (!_tiles.IsBlockKnown(x, y) && !(_tiles.IsKnown(x, y) && watch.ElapsedMilliseconds > 1500))
        {
            if (watch.ElapsedMilliseconds > Timeout) throw new TimeoutException($"no villages around ({x}|{y})");
            await Task.Delay(200, cancellationToken);
        }
        _tiles.Complete(x, y);
    }

    public async Task Show(int x, int y)
    {
        await _page.GetMapX().FillAsync($"{x}", new() { Timeout = Timeout });
        await _page.GetMapY().FillAsync($"{y}", new() { Timeout = Timeout });
        await _browser.ClickOrThrow(_page.GetMapSubmit());
        await Task.Delay(Random.Shared.Next(800, 1600));
    }

    /// <summary>Opens the details of the tile with a click on it.</summary>
    /// <exception cref="TimeoutException">Another tile or none opened.</exception>
    public async Task OpenTile(int x, int y, CancellationToken cancellationToken)
    {
        await Show(x, y);
        // The tile is in the middle of the map now
        await _page.GetMap().ClickAsync(new() { Timeout = Timeout });
        var watch = Stopwatch.StartNew();
        while (await _page.GetTileCoordinates() != (x, y))
        {
            if (watch.ElapsedMilliseconds > Timeout) throw new TimeoutException($"({x}|{y}) did not open");
            await Task.Delay(200, cancellationToken);
        }
    }

    public async Task CloseDialogs()
    {
        for (var i = 0; i < 3; i++)
        {
            var close = _page.GetDialogClose();
            if (await close.CountAsync() == 0) return;
            await _browser.Click(close.Last);
            await Task.Delay(500);
        }
    }
}
