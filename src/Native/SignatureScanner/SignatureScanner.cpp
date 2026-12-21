#include "SignatureScanner.hpp"

#include <cstring>

namespace fca::native {

namespace {

int HexValue(char ch) {
    if (ch >= '0' && ch <= '9') return ch - '0';
    if (ch >= 'a' && ch <= 'f') return ch - 'a' + 10;
    if (ch >= 'A' && ch <= 'F') return ch - 'A' + 10;
    return -1;
}

} // namespace

ParsedPattern SignatureScanner::Parse(std::string_view patternText) {
    ParsedPattern out{};
    size_t i = 0;
    bool foundAnchor = false;

    while (i < patternText.size()) {
        while (i < patternText.size() && (patternText[i] == ' ' || patternText[i] == '\t')) {
            ++i;
        }
        if (i >= patternText.size()) {
            break;
        }

        if (patternText[i] == '?') {
            out.bytes.push_back(0);
            out.mask.push_back(0x00);
            ++i;
            if (i < patternText.size() && patternText[i] == '?') {
                ++i;
            }
            continue;
        }

        if (i + 1 >= patternText.size()) {
            return ParsedPattern{};
        }

        int hi = HexValue(patternText[i]);
        int lo = HexValue(patternText[i + 1]);
        if (hi < 0 || lo < 0) {
            return ParsedPattern{};
        }

        if (!foundAnchor) {
            out.anchorIndex = out.bytes.size();
            foundAnchor = true;
        }

        out.bytes.push_back(static_cast<uint8_t>((hi << 4) | lo));
        out.mask.push_back(0xFF);
        i += 2;
    }

    // Reject empty or all-wildcard patterns.
    if (out.bytes.empty() || !foundAnchor) {
        return ParsedPattern{};
    }

    out.valid = true;
    return out;
}

SignatureScanResult SignatureScanner::ScanBuffer(
    const uint8_t* data,
    size_t size,
    uintptr_t baseAddressForRva,
    const ParsedPattern& pattern,
    uintptr_t bufferStartAddress) {

    SignatureScanResult result{};
    if (!data || !pattern.valid || size < pattern.bytes.size()) {
        result.status = pattern.valid ? ScanStatus::ZeroMatches : ScanStatus::InvalidPattern;
        return result;
    }

    const size_t patLen = pattern.bytes.size();
    const size_t maxStart = size - patLen;
    const size_t anchorIdx = pattern.anchorIndex;
    const uint8_t anchorByte = pattern.bytes[anchorIdx];
    const uintptr_t effectiveBase = bufferStartAddress ? bufferStartAddress : reinterpret_cast<uintptr_t>(data);

    size_t pos = 0;
    while (pos <= maxStart) {
        const size_t searchLen = (maxStart - pos) + 1;
        const void* hitPtr = std::memchr(data + pos + anchorIdx, anchorByte, searchLen);
        if (!hitPtr) {
            break;
        }

        const size_t candidate = static_cast<size_t>(static_cast<const uint8_t*>(hitPtr) - data) - anchorIdx;
        if (candidate > maxStart) {
            break;
        }

        bool matched = true;
        for (size_t j = 0; j < patLen; ++j) {
            if (pattern.mask[j] == 0xFF && data[candidate + j] != pattern.bytes[j]) {
                matched = false;
                break;
            }
        }

        if (matched) {
            ++result.matchCount;
            const uintptr_t matchAddr = effectiveBase + candidate;
            if (result.matchCount == 1) {
                result.address = matchAddr;
                if (baseAddressForRva && matchAddr >= baseAddressForRva) {
                    result.rva = static_cast<uint32_t>(matchAddr - baseAddressForRva);
                }
            } else {
                result.secondMatch = matchAddr;
                result.status = ScanStatus::AmbiguousMatches;
                return result;
            }
        }

        pos = candidate + 1;
    }

    result.status = (result.matchCount == 1) ? ScanStatus::UniqueMatch : ScanStatus::ZeroMatches;
    return result;
}

SignatureScanResult SignatureScanner::ScanSection(
    uintptr_t sectionStart,
    size_t sectionSize,
    uintptr_t moduleBase,
    std::string_view patternText) {

    ParsedPattern parsed = Parse(patternText);
    if (!parsed.valid) {
        return SignatureScanResult{};
    }

    return ScanBuffer(
        reinterpret_cast<const uint8_t*>(sectionStart),
        sectionSize,
        moduleBase,
        parsed,
        sectionStart);
}

bool SignatureScanner::MatchesExactBytes(uintptr_t address, std::string_view hexBytes) {
    ParsedPattern parsed = Parse(hexBytes);
    if (!address || !parsed.valid) {
        return false;
    }

    const auto* ptr = reinterpret_cast<const uint8_t*>(address);
    for (size_t i = 0; i < parsed.bytes.size(); ++i) {
        if (parsed.mask[i] == 0xFF && ptr[i] != parsed.bytes[i]) {
            return false;
        }
    }
    return true;
}

} // namespace fca::native
