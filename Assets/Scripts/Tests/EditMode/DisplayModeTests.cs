using NUnit.Framework;

public sealed class DisplayModeTests
{
    [TestCase(3456, 2234, 2160, TestName = "MacBook Pro 16")]
    [TestCase(3024, 1964, 1890, TestName = "MacBook Pro 14")]
    [TestCase(2560, 1664, 1600, TestName = "MacBook Air 13")]
    [TestCase(2880, 1864, 1800, TestName = "MacBook Air 15")]
    [TestCase(1920, 1080, 1080, TestName = "Full HD")]
    [TestCase(2560, 1600, 1600, TestName = "16 by 10 without notch")]
    [TestCase(3440, 1440, 1440, TestName = "Ultrawide")]
    [TestCase(2256, 1504, 1504, TestName = "3 by 2")]
    public void UsesTheAreaBelowTheNotch(int width, int height, int expected) =>
        Assert.AreEqual(expected, SettingsService.HeightBelowNotch(width, height));
}
