using AORebirth.Launcher.Core.Performance;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class WindowLayoutTests
    {
        [Fact]
        public void Ui_scale_follows_the_window_and_clamps_between_1_and_2()
        {
            Assert.Equal(1, LauncherChrome.Scale("Auto", 1120, 650));
            Assert.Equal(1, LauncherChrome.Scale("Auto", 800, 500));
            Assert.Equal(1.5, LauncherChrome.Scale("Auto", 1680, 975));
            Assert.Equal(1.5, LauncherChrome.Scale("Auto", 2240, 975));
            Assert.Equal(2, LauncherChrome.Scale("Auto", 4000, 2000));
            Assert.Equal(1, LauncherChrome.Scale("100", 4000, 2000));
            Assert.Equal(1.25, LauncherChrome.Scale("125", 4000, 2000));
            Assert.Equal(1.5, LauncherChrome.Scale("150", 1120, 650));
            Assert.Equal(1.75, LauncherChrome.Scale("175", 1120, 650));
            Assert.Equal(2, LauncherChrome.Scale("200", 1120, 650));
            Assert.Equal("Auto", LauncherChrome.NormalizeScale(null));
            Assert.Equal("Auto", LauncherChrome.NormalizeScale("nope"));
            Assert.Equal("150", LauncherChrome.NormalizeScale("150"));
        }

        [Fact]
        public void Saved_placement_must_sit_on_a_connected_monitor()
        {
            var monitors = new[]
            {
                new ScreenRect { X = 0, Y = 0, Width = 1920, Height = 1080 },
                new ScreenRect { X = 1920, Y = 0, Width = 3440, Height = 1440 }
            };
            Assert.True(LauncherChrome.IsOnScreen(200, 100, 1120, 650, monitors));
            Assert.True(LauncherChrome.IsOnScreen(2100, 40, 1120, 650, monitors));
            Assert.False(LauncherChrome.IsOnScreen(1800, 40, 1120, 650, new[]
            {
                new ScreenRect { X = 0, Y = 0, Width = 1920, Height = 1080 }
            }));
            Assert.False(LauncherChrome.IsOnScreen(-2000, -2000, 1120, 650, monitors));
            Assert.False(LauncherChrome.IsOnScreen(100, 100, 100, 100, monitors));
            Assert.False(LauncherChrome.IsOnScreen(100, 100, 1120, 650, new ScreenRect[0]));
            var leftOfPrimary = new[]
            {
                new ScreenRect { X = -1920, Y = 0, Width = 1920, Height = 1080 }
            };
            Assert.True(LauncherChrome.IsOnScreen(-1700, 40, 1120, 650, leftOfPrimary));
        }
    }
}
