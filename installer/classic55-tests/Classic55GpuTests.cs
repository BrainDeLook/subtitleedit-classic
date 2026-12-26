using System;
using System.Linq;
using Nikse.SubtitleEdit.Logic;
namespace Classic54Tests
{
 public class Classic55GpuTests
 {
  [Theory]
  [InlineData("32.0.15.8157","581.57")]
  [InlineData("31.0.15.3623","536.23")]
  [InlineData("27.21.14.5671","456.71")]
  [InlineData("a.b.c.d",null)]
  public void DriverVersion_UsesNvidiaVersion(string windows,string expected)=>Assert.Equal(expected,GpuCapabilityHelper.NvidiaVersionFromWindowsDriverVersion(windows));
  [Theory]
  [InlineData(8,9,"581.57",GpuBuild.Cuda13)]
  [InlineData(6,1,"581.57",GpuBuild.Cuda12)]
  [InlineData(8,9,"536.23",GpuBuild.Cuda12)]
  [InlineData(3,5,"456.71",GpuBuild.Vulkan)]
  public void RecommendedBuild_RespectsDriverAndComputeCapability(int major,int minor,string driver,GpuBuild expected)
  {
   var gpu=new GpuInfo("NVIDIA GPU",GpuVendor.Nvidia,driver,ComputeCapability:new Version(major,minor));
   Assert.Equal(expected,GpuBuildHint.Recommend(new GpuCapability(new[]{gpu},true,true),GpuBuild.Cpu,GpuBuild.Vulkan,GpuBuild.Cuda12,GpuBuild.Cuda13));
  }
  [Fact] public void NonCudaAndMissingDrivers_FallBackOnlyToAvailableBuilds()
  {
   var amd=new GpuInfo("AMD Radeon",GpuVendor.Amd);
   Assert.Equal(GpuBuild.Vulkan,GpuBuildHint.Recommend(new GpuCapability(new[]{amd},true,true),GpuBuild.Cpu,GpuBuild.Vulkan,GpuBuild.Cuda13));
   Assert.Equal(GpuBuild.Cpu,GpuBuildHint.Recommend(new GpuCapability(new[]{amd},false,false),GpuBuild.Cpu,GpuBuild.Vulkan));
   Assert.Equal(GpuBuild.Cpu,GpuBuildHint.Recommend(GpuCapability.None,GpuBuild.Cpu,GpuBuild.Vulkan,GpuBuild.Cuda13));
  }
  [Fact] public void DeviceZero_GovernsCudaSupport_OnMultiGpuSystems()
  {
   var capability=new GpuCapability(new[]{new GpuInfo("GTX 1080",GpuVendor.Nvidia,"581.57",CudaIndex:0,ComputeCapability:new Version(6,1)),new GpuInfo("RTX 4070",GpuVendor.Nvidia,"581.57",CudaIndex:1,ComputeCapability:new Version(8,9))},true,true,13000);
   Assert.False(GpuBuildHint.CanRun(capability,GpuBuild.Cuda13));Assert.True(GpuBuildHint.CanRun(capability,GpuBuild.Cuda12));
   var swapped=capability with{Gpus=capability.Gpus.Select(g=>g with{CudaIndex=1-g.CudaIndex}).ToArray()};Assert.True(GpuBuildHint.CanRun(swapped,GpuBuild.Cuda13));
  }
  [Fact] public void RegistryDetection_IsCached_AndNeedsNoHelperProcess()
  {
   var detected=GpuCapabilityHelper.Detect();Assert.NotNull(detected);Assert.Same(detected,GpuCapabilityHelper.Detect());
   Assert.Contains(GpuCapabilityHelper.RecommendVariant(detected),new[]{"cpu","vulkan","cuda"});
  }
 }
}
