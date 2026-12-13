using AORebirth.Launcher.Core.Performance;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class TitleBarLayoutTests
    {
        [Theory]
        [InlineData(1.0)]
        [InlineData(1.25)]
        [InlineData(1.5)]
        public void Account_and_Discord_keep_their_full_width_at_the_minimum_window(double dpi)
        {
            var fit = TitleBarLayout.Arrange(1120, 650, dpi, 1, 80, 78);
            Assert.True(fit.ShowAccount);
            Assert.True(fit.ShowDiscord);
            Assert.False(fit.ShowOverflow);
            Assert.False(fit.AccountClipped);
            Assert.Equal(80, fit.AccountSlotWidth);
            Assert.Equal(78, fit.DiscordSlotWidth);
            Assert.True(fit.RightClusterWidth > 250);
            Assert.True(fit.BrandWidth + fit.RightClusterWidth < 1120);
            Assert.Equal(1, fit.TabScale);
        }

        [Theory]
        [InlineData(1.25)]
        [InlineData(1.5)]
        public void Larger_ui_scales_do_not_clip_the_account_button(double uiScale)
        {
            var fit = TitleBarLayout.Arrange(1120, 650, 1.5, uiScale, 80, 78);
            Assert.False(fit.AccountClipped);
            Assert.True(fit.ShowAccount);
            Assert.Equal(80, fit.AccountSlotWidth);
            Assert.True(fit.TabScale > 0);
            Assert.True(fit.TabScale < 1);
        }

        [Fact]
        public void A_tight_window_moves_account_and_discord_into_overflow()
        {
            var fit = TitleBarLayout.Arrange(1120, 650, 1.25, 2, 80, 78);
            Assert.False(fit.AccountClipped);
            Assert.False(fit.ShowAccount);
            Assert.False(fit.ShowDiscord);
            Assert.True(fit.ShowOverflow);
            Assert.Equal(0, fit.AccountSlotWidth);
            Assert.True(fit.TabScale > 0);
        }
    }
}
