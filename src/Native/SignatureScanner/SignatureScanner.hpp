#pragma once

#include <cstddef>
#include <cstdint>
#include <string_view>
#include <vector>

namespace fca::native {

struct ParsedPattern {
    std::vector<uint8_t> bytes;
    std::vector<uint8_t> mask; // 0xFF = exact byte, 0x00 = wildcard
    size_t anchorIndex = 0;
    bool valid = false;
};

enum class ScanStatus {
    InvalidPattern = 0,
    ZeroMatches = 1,
    UniqueMatch = 2,
    AmbiguousMatches = 3
};

struct SignatureScanResult {
    ScanStatus status = ScanStatus::InvalidPattern;
    uintptr_t address = 0;
    uint32_t rva = 0;
    size_t matchCount = 0;
    uintptr_t secondMatch = 0;
};

/// Fail-safe masked byte signature scanner following INSTRUCTIONS.md §4.
/// Always scans the entire provided buffer to detect ambiguity (>= 2 matches).
class SignatureScanner {
public:
    static ParsedPattern Parse(std::string_view patternText);

    static SignatureScanResult ScanBuffer(
        const uint8_t* data,
        size_t size,
        uintptr_t baseAddressForRva,
        const ParsedPattern& pattern,
        uintptr_t bufferStartAddress = 0);

    static SignatureScanResult ScanSection(
        uintptr_t sectionStart,
        size_t sectionSize,
        uintptr_t moduleBase,
        std::string_view patternText);

    static bool MatchesExactBytes(uintptr_t address, std::string_view hexBytes);
};

} // namespace fca::native
