using System.Collections.Generic;
using AORebirth.Launcher.Core.Dimensions;
using AORebirth.Launcher.Core.Launch;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class LoginServerTests
    {
        [Theory]
        [InlineData("2.24.96.30", 509614082u, "IA509614082")]
        [InlineData("37.18.192.41", 700453413u, "IA700453413")]
        [InlineData("127.0.0.1", 16777343u, "IA16777343")]
        public void Encodes_ipv4_as_a_little_endian_ia_token(string host, uint encoded, string token)
        {
            uint actual;
            string ipv4;
            Assert.True(LoginServerAddress.TryEncode(host, out actual, out ipv4));
            Assert.Equal(encoded, actual);
            Assert.Equal(host, ipv4);
            Assert.Equal(token, LoginServerAddress.FormatToken(actual));
        }

        [Fact]
        public void Hostname_resolves_to_the_first_ipv4()
        {
            uint encoded;
            string ipv4;
            Assert.True(LoginServerAddress.TryEncode("cm.d1.funcom.com", out encoded, out ipv4));
            Assert.Equal(700453413u, encoded);
            Assert.Equal("37.18.192.41", ipv4);
        }

        [Fact]
        public void Argument_builder_uses_the_selected_dimension_address()
        {
            var diagnostics = new List<string>();
            var rebirth = DimensionAt("AORebirth", "2.24.96.30", 7500, DimensionOperator.AORebirth);
            Assert.Equal(
                "IA509614082 IP7500 DU",
                LaunchArgumentBuilder.Build(rebirth, new[] { rebirth }, "", diagnostics));
            Assert.Contains("Login server 2.24.96.30:7500", diagnostics);

            diagnostics.Clear();
            var rubiKa = DimensionAt("Rubi-Ka", "37.18.192.41", 7505, DimensionOperator.Funcom);
            Assert.Equal(
                "IA700453413 IP7505 DU",
                LaunchArgumentBuilder.Build(rubiKa, new[] { rubiKa }, "", diagnostics));
            Assert.Contains("Login server 37.18.192.41:7505", diagnostics);

            diagnostics.Clear();
            var local = DimensionAt("AORebirth Local", "127.0.0.1", 7500, DimensionOperator.AORebirth);
            Assert.Equal(
                "IA16777343 IP7500 DU",
                LaunchArgumentBuilder.Build(local, new[] { rebirth, local }, "", diagnostics));
            Assert.Contains("Login server 127.0.0.1:7500", diagnostics);
        }

        private static Dimension DimensionAt(string name, string host, int port, DimensionOperator op)
        {
            return new Dimension(name + "@" + host + ":" + port, name, "", host, port, "", "18.8.62", op);
        }
    }
}
