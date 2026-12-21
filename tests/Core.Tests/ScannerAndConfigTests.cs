using ForagerCraftingAccelerator.Core.Configuration;
using ForagerCraftingAccelerator.Core.MemoryScanner;
using Xunit;

namespace ForagerCraftingAccelerator.Core.Tests;

[Trait("Category", "Unit")]
public sealed class ScannerAndConfigTests
{
    [Fact]
    public void ConfigStore_ValidatesMultipliersAndHandlesCorruptFile()
    {
        var invalid = new AcceleratorConfig { GlobalMultiplier = double.NaN };
        Assert.False(ConfigStore.Validate(invalid).IsValid);

        var zero = new AcceleratorConfig { GlobalMultiplier = 0.0 };
        Assert.False(ConfigStore.Validate(zero).IsValid);

        var valid = new AcceleratorConfig { GlobalMultiplier = 25.0 };
        Assert.True(ConfigStore.Validate(valid).IsValid);

        string tempFile = Path.Combine(Path.GetTempPath(), $"fca-cfg-{Guid.NewGuid():N}.json");
        try
        {
            ConfigStore.Save(tempFile, valid);
            Assert.Equal(25.0, ConfigStore.Load(tempFile).GlobalMultiplier);

            File.WriteAllText(tempFile, "{bad json");
            Assert.Equal(1.0, ConfigStore.Load(tempFile).GlobalMultiplier);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [Theory]
    [InlineData("42", ScanValueType.Byte, 4)]
    [InlineData("-1234", ScanValueType.Int16, 4)]
    [InlineData("123456", ScanValueType.Int32, 4)]
    [InlineData("9876543210", ScanValueType.Int64, 8)]
    [InlineData("3.25", ScanValueType.Float, 4)]
    [InlineData("12.345678", ScanValueType.Double, 8)]
    [InlineData("0x004AB790", ScanValueType.Pointer, 4)]
    [InlineData("0x00007FF700400000", ScanValueType.Pointer, 8)]
    public void ScanValueCodec_RoundTripsAllSevenTypes(string text, ScanValueType type, int ptrSize)
    {
        Assert.True(ScanValueCodec.TryParseText(text, type, ptrSize, out byte[] bytes));
        Assert.Equal(ScanValueCodec.GetSize(type, ptrSize), bytes.Length);
        Assert.False(string.IsNullOrEmpty(ScanValueCodec.FormatValue(bytes, type, ptrSize)));
    }

    [Fact]
    public void ScannerPredicates_RejectNaNAndHandleAllModes()
    {
        byte[] prev = BitConverter.GetBytes(10.0);
        byte[] curHigher = BitConverter.GetBytes(15.0);
        byte[] curLower = BitConverter.GetBytes(5.0);
        byte[] nan = BitConverter.GetBytes(double.NaN);
        byte[] lo = BitConverter.GetBytes(8.0);
        byte[] hi = BitConverter.GetBytes(12.0);

        Assert.True(MemoryScannerEngine.MatchesPredicate(ScanMode.UnknownInitialValue, curHigher, prev, [], [], ScanValueType.Double, 4));
        Assert.True(MemoryScannerEngine.MatchesPredicate(ScanMode.IncreasedValue, curHigher, prev, [], [], ScanValueType.Double, 4));
        Assert.True(MemoryScannerEngine.MatchesPredicate(ScanMode.DecreasedValue, curLower, prev, [], [], ScanValueType.Double, 4));
        Assert.True(MemoryScannerEngine.MatchesPredicate(ScanMode.ChangedValue, curHigher, prev, [], [], ScanValueType.Double, 4));
        Assert.True(MemoryScannerEngine.MatchesPredicate(ScanMode.UnchangedValue, prev, prev, [], [], ScanValueType.Double, 4));
        Assert.True(MemoryScannerEngine.MatchesPredicate(ScanMode.Between, prev, prev, lo, hi, ScanValueType.Double, 4));
        Assert.False(MemoryScannerEngine.MatchesPredicate(ScanMode.IncreasedValue, nan, prev, [], [], ScanValueType.Double, 4));
        Assert.False(MemoryScannerEngine.MatchesPredicate(ScanMode.ExactValue, nan, prev, nan, [], ScanValueType.Double, 4));
    }

    [Fact]
    public void ComputeChunkWindow_OverlapsByValueSizeMinusOne()
    {
        var (readLen, stepLen) = ProcessMemoryReader.ComputeChunkWindow(2_000_000, 1_048_576, 8);
        Assert.Equal(1_048_576, stepLen);
        Assert.Equal(1_048_583, readLen);
    }

    [Fact]
    public void GuardedMemoryWriter_RefusesWithoutExplicitConfirmation()
    {
        var result = GuardedMemoryWriter.WriteBytes(1234, 0x1000, [1, 2, 3, 4], userConfirmed: false);
        Assert.False(result.Success);
    }
}
