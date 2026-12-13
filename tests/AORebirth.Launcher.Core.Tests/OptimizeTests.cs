using AORebirth.Launcher.Core.Performance;
using Xunit;

namespace AORebirth.Launcher.Core.Tests
{
    public class OptimizeTests
    {
        [Fact]
        public void Compat_flags_merge_and_restore_without_clobbering()
        {
            var merged = AppCompatLayers.MergeFullscreenOptimizationOff("~ HIGHDPIAWARE");
            Assert.Equal("~ HIGHDPIAWARE DISABLEDXMAXIMIZEDWINDOWEDMODE", merged);
            Assert.Equal("~ HIGHDPIAWARE", AppCompatLayers.RemoveFullscreenOptimizationOff(merged));

            var again = AppCompatLayers.MergeFullscreenOptimizationOff(merged);
            Assert.Equal(merged, again);
            Assert.Equal("~ DISABLEDXMAXIMIZEDWINDOWEDMODE", AppCompatLayers.MergeFullscreenOptimizationOff(""));
            Assert.Equal("", AppCompatLayers.RemoveFullscreenOptimizationOff("~ DISABLEDXMAXIMIZEDWINDOWEDMODE"));
        }

        [Fact]
        public void Dxvk_conf_sets_memory_options_and_keeps_other_lines()
        {
            var original = "d3d9.maxFrameRate = 0\r\nd3d9.presentInterval = 0\r\n# keep me\r\n";
            var edited = DxvkConfEditor.ApplyMemoryLimits(original);
            edited = DxvkConfEditor.Set(edited, DxvkConfEditor.FrameRateKey, "144");
            Assert.Contains("d3d9.maxFrameRate = 144", edited);
            Assert.Contains("d3d9.presentInterval = 0", edited);
            Assert.Contains("d3d9.textureMemory = 64", edited);
            Assert.Contains("dxvk.trackPipelineLifetime = True", edited);
            Assert.Contains("d3d9.maxAvailableMemory = 2048", edited);
            Assert.Contains("# keep me", edited);
            Assert.DoesNotContain("evictManagedOnUnlock", edited);

            var restored = DxvkConfEditor.Set(edited, DxvkConfEditor.FrameRateKey, "0");
            restored = DxvkConfEditor.Remove(restored, DxvkConfEditor.TextureMemoryKey);
            restored = DxvkConfEditor.Remove(restored, DxvkConfEditor.PipelineLifetimeKey);
            restored = DxvkConfEditor.Remove(restored, DxvkConfEditor.AvailableMemoryKey);
            Assert.Contains("d3d9.maxFrameRate = 0", restored);
            Assert.Contains("d3d9.presentInterval = 0", restored);
            Assert.DoesNotContain("textureMemory", restored);
            Assert.DoesNotContain("trackPipelineLifetime", restored);
        }

        [Fact]
        public void Graphics_presets_only_change_confirmed_prefs_keys()
        {
            var xml = "<?xml version=\"1.0\"?>\r\n<Root>\r\n"
                + "    <Value name=\"DisplayAnisotropicQuality\" value=\"16\" />\r\n"
                + "    <Value name=\"DisplayFXAAMode\" value=\"2\" />\r\n"
                + "    <Value name=\"GUIName\" value='&quot;Verdana&quot;' />\r\n"
                + "    <Archive name=\"LauncherConfig\">\r\n"
                + "        <Value name=\"DisplayFXAAMode\" value=\"9\" />\r\n"
                + "    </Archive>\r\n"
                + "</Root>\r\n";
            var performance = AoGraphicsPresets.Apply(xml, AoGraphicsPresets.Performance);
            Assert.Contains("<Value name=\"DisplayStripMIPs\" value=\"2\" />", performance);
            Assert.Contains("<Value name=\"DisplayAnisotropicQuality\" value=\"0\" />", performance);
            Assert.Contains("<Value name=\"DisplayFXAAMode\" value=\"0\" />", performance);
            Assert.Contains("<Value name=\"GUIName\" value='&quot;Verdana&quot;' />", performance);
            Assert.Contains("<Value name=\"DisplayFXAAMode\" value=\"9\" />", performance);

            var quality = AoGraphicsPresets.Apply(performance, AoGraphicsPresets.Quality);
            Assert.Contains("DisplayStripMIPs\" value=\"0\"", quality);
            Assert.Contains("DisplayAnisotropicQuality\" value=\"16\"", quality);
            Assert.Contains("DisplayFXAAMode\" value=\"2\"", quality);
            string archive;
            Assert.True(AoPrefsService.TryReadRootValue(quality, "GUIName", out archive));
            Assert.Equal("&quot;Verdana&quot;", archive);
        }

        [Fact]
        public void Refresh_rate_falls_back_and_keeps_a_manual_cap()
        {
            Assert.Equal(144, RefreshRates.Choose(144));
            Assert.Equal(60, RefreshRates.Choose(0));
            Assert.Equal(60, RefreshRates.Choose(500));
            Assert.False(RefreshRates.KeepManualCap("Unlimited", 144));
            Assert.False(RefreshRates.KeepManualCap("144", 144));
            Assert.True(RefreshRates.KeepManualCap("100", 144));
        }

        [Fact]
        public void Power_plan_and_gpu_tips_follow_the_machine()
        {
            Assert.True(PowerPlanChoice.ShouldSwitch(PowerPlanChoice.Balanced));
            Assert.True(PowerPlanChoice.ShouldSwitch(PowerPlanChoice.PowerSaver));
            Assert.False(PowerPlanChoice.ShouldSwitch(PowerPlanChoice.HighPerformance));
            Assert.Equal(
                PowerPlanChoice.Ultimate,
                PowerPlanChoice.ChooseTarget(new[] { PowerPlanChoice.HighPerformance, PowerPlanChoice.Ultimate }));
            Assert.Equal(
                PowerPlanChoice.HighPerformance,
                PowerPlanChoice.ChooseTarget(new[] { PowerPlanChoice.HighPerformance }));
            Assert.Equal("AMD", GpuVendorTips.Classify("AMD Radeon RX 6750 XT"));
            Assert.Contains("Anti-Lag", GpuVendorTips.Recommendation("AMD"));
            Assert.Equal("NVIDIA", GpuVendorTips.Classify("NVIDIA GeForce RTX 3060"));
            Assert.Contains("Low Latency", GpuVendorTips.Recommendation("NVIDIA"));
            Assert.Equal("Intel", GpuVendorTips.Classify("Intel(R) UHD Graphics"));
            Assert.Contains("defaults", GpuVendorTips.Recommendation("Intel"));
        }
    }
}
