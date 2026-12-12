namespace ApexUI.Tests;

public sealed class GpuWorkerTests
{
    [Fact]
    public void A_platform_that_offers_no_gpu_worker_reports_none()
    {
        IPlatform platform = new TestPlatform();

        Assert.Null(platform.GpuWorker);
    }
}
