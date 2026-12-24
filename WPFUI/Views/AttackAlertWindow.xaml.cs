using System;
using System.IO;
using System.Media;
using System.Text;
using System.Windows;

using MainCore.Shared.Notifications;

namespace WPFUI.Views
{
    /// <summary>
    /// One window for all attack alerts. It stays on top without taking the focus, and does not block the bot.
    /// </summary>
    public partial class AttackAlertWindow : Window
    {
        private const int MaxAlerts = 100;

        private static AttackAlertWindow _current;

        private readonly SoundPlayer _player = new(CreateAlarm());

        public AttackAlertWindow()
        {
            InitializeComponent();
        }

        public static void ShowAlert(AttackDetected alert)
        {
            if (_current is null)
            {
                _current = new AttackAlertWindow();
                // An owner would hide this window while the main window is minimized, so only follow its closing
                var mainWindow = Application.Current.MainWindow;
                if (mainWindow is not null) mainWindow.Closed += _current.OnMainWindowClosed;
                _current.Show();
            }

            _current.Add(alert);
        }

        private void Add(AttackDetected alert)
        {
            Alerts.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {alert.VillageName} ({alert.AccountName}): {alert.NewAttacks} new, {alert.IncomingAttacks} incoming");
            if (Alerts.Items.Count > MaxAlerts) Alerts.Items.RemoveAt(MaxAlerts);

            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;

            if (!alert.PlaySound) return;
            _player.PlayLooping();
            StopSoundButton.IsEnabled = true;
        }

        private void StopSound()
        {
            _player.Stop();
            StopSoundButton.IsEnabled = false;
        }

        protected override void OnClosed(EventArgs e)
        {
            StopSound();
            _player.Dispose();
            var mainWindow = Application.Current?.MainWindow;
            if (mainWindow is not null) mainWindow.Closed -= OnMainWindowClosed;
            _current = null;
            base.OnClosed(e);
        }

        private void OnMainWindowClosed(object sender, EventArgs e) => Close();

        private void StopSoundButton_Click(object sender, RoutedEventArgs e) => StopSound();

        private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

        /// <summary>Two short tones and a pause, as a 16-bit mono WAV.</summary>
        private static MemoryStream CreateAlarm()
        {
            const int sampleRate = 22050;
            const int samples = sampleRate;
            const int dataSize = samples * sizeof(short);

            var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
            {
                writer.Write("RIFF"u8);
                writer.Write(36 + dataSize);
                writer.Write("WAVEfmt "u8);
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * sizeof(short));
                writer.Write((short)sizeof(short));
                writer.Write((short)16);
                writer.Write("data"u8);
                writer.Write(dataSize);

                for (var i = 0; i < samples; i++)
                {
                    var time = (double)i / sampleRate;
                    var frequency = time switch
                    {
                        < 0.3 => 880,
                        < 0.6 => 660,
                        _ => 0,
                    };
                    writer.Write((short)(Math.Sin(2 * Math.PI * frequency * time) * short.MaxValue * 0.6));
                }
            }

            stream.Position = 0;
            return stream;
        }
    }
}
