using ForagerCraftingAccelerator.Core.GameDetection;
using ForagerCraftingAccelerator.Core.VersionProfiles;
using Xunit;

namespace ForagerCraftingAccelerator.Core.Tests;

[Trait("Category", "Unit")]
public sealed class VersionProfileTests
{
    private static readonly string FakeExeHash = new('a', 64);
    private static readonly string FakeTextHash = new('b', 64);

    private static VersionProfile CreateSampleProfile(string arch = "x86") => new()
    {
        SchemaVersion = 1,
        ProfileId = "test-profile",
        GameVersion = "4.1.9",
        Architecture = arch,
        Hashes = new ProfileHashes
        {
            ExeSha256 = FakeExeHash,
            TextSha256 = FakeTextHash,
            DataWinSha256 = null
        },
        Runtime = new ProfileRuntime { Engine = "GameMaker-YYC", Version = "17" },
        Modules = ["Forager.exe"],
        Hooks =
        [
            new ProfileHookEntry { Id = "h_verified", Category = "Workbench", Rva = "0x1000", Verified = true },
            new ProfileHookEntry { Id = "h_unverified", Category = "Queue", Rva = "0x2000", Verified = false }
        ]
    };

    [Fact]
    public void Match_ExactMatch_SucceedsAndSeparatesVerifiedHooks()
    {
        var fp = new GameFingerprints(FakeExeHash, FakeTextHash, 100, false, 0, null, false, false);
        var result = VersionProfileMatcher.Match([CreateSampleProfile("x86")], TargetArchitecture.X86, fp);

        Assert.True(result.IsMatch);
        Assert.Equal(["h_verified"], result.VerifiedHooks);
        Assert.Equal(["h_unverified"], result.SkippedUnverifiedHooks);
    }

    [Fact]
    public void Match_RejectsArchitectureAndHashMismatches()
    {
        var fp = new GameFingerprints(FakeExeHash, FakeTextHash, 100, false, 0, null, false, false);

        // Wrong arch
        Assert.False(VersionProfileMatcher.Match([CreateSampleProfile("x86")], TargetArchitecture.X64, fp).IsMatch);

        // Single-char exe hash flip
        var badExeFp = fp with { ExeSha256 = "c" + FakeExeHash[1..] };
        Assert.False(VersionProfileMatcher.Match([CreateSampleProfile("x86")], TargetArchitecture.X86, badExeFp).IsMatch);

        // Single-char .text hash flip
        var badTextFp = fp with { TextSectionSha256 = "d" + FakeTextHash[1..] };
        Assert.False(VersionProfileMatcher.Match([CreateSampleProfile("x86")], TargetArchitecture.X86, badTextFp).IsMatch);
    }

    [Fact]
    public void ValidateProfileStructure_RejectsInvalidSchemaAndHashes()
    {
        var badSchema = CreateSampleProfile() with { SchemaVersion = 99 };
        Assert.NotNull(VersionProfileMatcher.ValidateProfileStructure(badSchema));

        var badHash = CreateSampleProfile() with { Hashes = new ProfileHashes { ExeSha256 = "SHORT", TextSha256 = FakeTextHash } };
        Assert.NotNull(VersionProfileMatcher.ValidateProfileStructure(badHash));
    }
}
