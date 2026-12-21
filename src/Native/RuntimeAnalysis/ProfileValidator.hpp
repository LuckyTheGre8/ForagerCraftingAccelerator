#pragma once

#include <cstdint>
#include <string>
#include <vector>

namespace fca::native {

struct ExpectedBuildFingerprint {
    std::string profileId;
    std::string architecture; // "x86" or "x64"
    std::string exeSha256;
    std::string textSha256;
};

struct RuntimeBuildFingerprint {
    std::string architecture;
    std::string exeSha256;
    std::string textSha256;
    bool valid = false;
};

struct ProfileValidationResult {
    bool compatible = false;
    std::string reason;
    RuntimeBuildFingerprint actual{};
};

/// Computes disk-based SHA-256 hashes (matching Core GameFingerprintCalculator) via Windows CNG
/// and strictly validates architecture + exe hash + .text hash before any hook may install.
class ProfileValidator {
public:
    static std::string CurrentBinaryArchitecture();
    static std::string ComputeSha256Hex(const uint8_t* data, size_t size);
    static RuntimeBuildFingerprint ComputeExecutableFingerprint(const std::wstring& exePath);
    static ProfileValidationResult Validate(const std::wstring& exePath, const ExpectedBuildFingerprint& expected);
};

} // namespace fca::native
