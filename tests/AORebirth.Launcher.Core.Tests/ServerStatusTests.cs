using AORebirth.Launcher.Core.Status;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class ServerStatusTests
    {
        private const string LiveShape =
            "{\"ok\":true,\"online\":true,\"onlineUsers\":9,\"statusText\":\"Online\",\"generatedAt\":\"2026-12-13T17:10:12.968871Z\",\"ageSeconds\":36,\"stale\":false,\"services\":{\"accountBroker\":true,\"loginEngine\":true,\"chatEngine\":true,\"zoneEngine\":true}}";

        [Fact]
        public void Parses_the_live_server_status_document()
        {
            ServerStatus status;
            Assert.True(ServerStatusJson.TryParse(LiveShape, out status));
            Assert.True(status.Ok);
            Assert.True(status.Online);
            Assert.Equal(9, status.OnlineUsers);
            Assert.Equal("Online", status.StatusText);
            Assert.Equal("Online (9 players)", status.PresenceLabel);
        }

        [Fact]
        public void Parses_an_offline_status_and_rejects_bad_json()
        {
            ServerStatus status;
            Assert.True(ServerStatusJson.TryParse(
                "{ \"ok\" : false, \"online\" : false, \"onlineUsers\" : 0, \"statusText\" : \"Offline\" }",
                out status));
            Assert.False(status.Online);
            Assert.Equal(0, status.OnlineUsers);
            Assert.Equal("Offline", status.PresenceLabel);

            Assert.True(ServerStatusJson.TryParse(
                "{\"ok\":true,\"online\":true,\"onlineUsers\":1,\"statusText\":\"Online\"}",
                out status));
            Assert.Equal("Online (1 player)", status.PresenceLabel);

            Assert.False(ServerStatusJson.TryParse("not json", out status));
            Assert.Null(status);
            Assert.False(ServerStatusJson.TryParse("{\"ok\":true,\"online\":true}", out status));
            Assert.False(ServerStatusJson.TryParse("{\"ok\":true,\"online\":true,\"onlineUsers\":-1,\"statusText\":\"Online\"}", out status));
        }
    }
}
