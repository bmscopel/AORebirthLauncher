using AORebirth.Launcher.Core.Performance;
using AORebirth.Launcher.Core.Settings;
using AORebirth.Launcher.Core.Ui;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class UiTextTests
    {
        [Fact]
        public void Ui_strings_are_english_and_a_saved_language_is_ignored()
        {
            var count = 0;
            foreach (var key in UiText.Keys)
            {
                var text = UiText.Get(key);
                Assert.False(string.IsNullOrEmpty(text));
                Assert.DoesNotContain("JOGAR", text);
                Assert.DoesNotContain("jogadores", text);
                count++;
            }

            Assert.True(count > 40);
            Assert.Equal("PLAY  ›", UiText.Get("Play"));
            Assert.Equal("LAUNCHER", UiText.Get("NavLauncher"));
            Assert.Equal("Launching...", UiText.Get("Launching"));
            Assert.Equal("12 players", UiText.Format("Players", "12"));

            var saved = LauncherSettingsJson.Parse("{\"language\":\"pt-BR\",\"dryRun\":false}");
            Assert.False(saved.Settings.DryRun);
            Assert.DoesNotContain("language", LauncherSettingsJson.Serialize(saved.Settings));
        }

        [Fact]
        public void News_cards_keep_date_link_and_excerpt()
        {
            var html = "<font color=lightblue>Patch notes 2026-12-01</font>"
                + "<p>Shadowlands rewards were tuned. <a href=\"https://ao-rebirth.com/news/patch\">Read more</a> and a very long sentence that should be cut once the excerpt passes the limit of one hundred and forty characters in the card.</p>";
            var notes = LauncherNewsParser.Parse(html);
            Assert.Contains(notes, note =>
                note.Title.Contains("Patch notes")
                && note.Date == "2026-12-01"
                && note.Url == "https://ao-rebirth.com/news/patch"
                && note.Excerpt.EndsWith("..."));
        }
    }
}
