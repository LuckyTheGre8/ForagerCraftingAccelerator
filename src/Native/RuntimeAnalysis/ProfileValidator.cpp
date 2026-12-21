#include "ProfileValidator.hpp"

#include <Windows.h>
#include <bcrypt.h>
#include <algorithm>
#include <cstring>
#include <fstream>
#include <vector>

#pragma comment(lib, "bcrypt.lib")

namespace fca::native {

namespace {

constexpr char kHexChars[] = "0123456789abcdef";

std::string BytesToLowerHex(const uint8_t* bytes, size_t len) {
    std::string out;
    out.resize(len * 2);
    for (size_t i = 0; i < len; ++i) {
        out[i * 2] = kHexChars[(bytes[i] >> 4) & 0x0F];
        out[i * 2 + 1] = kHexChars[bytes[i] & 0x0F];
    }
    return out;
}

bool ReadFileBytes(const std::wstring& path, std::vector<uint8_t>& out) {
    std::ifstream file(path, std::ios::binary | std::ios::ate);
    if (!file) {
        return false;
    }
    const std::streamsize size = file.tellg();
    if (size <= 0) {
        return false;
    }
    file.seekg(0, std::ios::beg);
    out.resize(static_cast<size_t>(size));
    return static_cast<bool>(file.read(reinterpret_cast<char*>(out.data()), size));
}

} // namespace

std::string ProfileValidator::CurrentBinaryArchitecture() {
#if defined(_M_IX86)
    return "x86";
#elif defined(_M_X64)
    return "x64";
#else
    return "unknown";
#endif
}

std::string ProfileValidator::ComputeSha256Hex(const uint8_t* data, size_t size) {
    BCRYPT_ALG_HANDLE hAlg = nullptr;
    BCRYPT_HASH_HANDLE hHash = nullptr;
    std::string result;

    if (BCryptOpenAlgorithmProvider(&hAlg, BCRYPT_SHA256_ALGORITHM, nullptr, 0) != 0) {
        return result;
    }

    if (BCryptCreateHash(hAlg, &hHash, nullptr, 0, nullptr, 0, 0) == 0) {
        if (BCryptHashData(hHash, const_cast<PUCHAR>(data), static_cast<ULONG>(size), 0) == 0) {
            uint8_t digest[32]{};
            if (BCryptFinishHash(hHash, digest, sizeof(digest), 0) == 0) {
                result = BytesToLowerHex(digest, sizeof(digest));
            }
        }
        BCryptDestroyHash(hHash);
    }

    BCryptCloseAlgorithmProvider(hAlg, 0);
    return result;
}

RuntimeBuildFingerprint ProfileValidator::ComputeExecutableFingerprint(const std::wstring& exePath) {
    RuntimeBuildFingerprint fp{};
    std::vector<uint8_t> bytes;
    if (!ReadFileBytes(exePath, bytes) || bytes.size() < 64) {
        return fp;
    }

    const auto* dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(bytes.data());
    if (dos->e_magic != IMAGE_DOS_SIGNATURE || dos->e_lfanew <= 0) {
        return fp;
    }

    const size_t peOff = static_cast<size_t>(dos->e_lfanew);
    if (peOff + sizeof(DWORD) + sizeof(IMAGE_FILE_HEADER) > bytes.size()) {
        return fp;
    }

    const auto* nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(bytes.data() + peOff);
    if (nt->Signature != IMAGE_NT_SIGNATURE) {
        return fp;
    }

    if (nt->FileHeader.Machine == IMAGE_FILE_MACHINE_I386) {
        fp.architecture = "x86";
    } else if (nt->FileHeader.Machine == IMAGE_FILE_MACHINE_AMD64) {
        fp.architecture = "x64";
    } else {
        fp.architecture = "unsupported";
    }

    fp.exeSha256 = ComputeSha256Hex(bytes.data(), bytes.size());

    const size_t secTableOff = peOff + sizeof(DWORD) + sizeof(IMAGE_FILE_HEADER) + nt->FileHeader.SizeOfOptionalHeader;
    const size_t secCount = nt->FileHeader.NumberOfSections;
    if (secTableOff + secCount * sizeof(IMAGE_SECTION_HEADER) > bytes.size()) {
        return fp;
    }

    const auto* sections = reinterpret_cast<const IMAGE_SECTION_HEADER*>(bytes.data() + secTableOff);
    for (size_t i = 0; i < secCount; ++i) {
        char nameBuf[9]{};
        std::memcpy(nameBuf, sections[i].Name, 8);
        if (std::strcmp(nameBuf, ".text") == 0) {
            const size_t vSize = sections[i].Misc.VirtualSize;
            const size_t rSize = sections[i].SizeOfRawData;
            const size_t hashLen = (vSize > 0) ? (std::min)(vSize, rSize) : rSize;
            const size_t rawPtr = sections[i].PointerToRawData;
            if (rawPtr + hashLen <= bytes.size()) {
                fp.textSha256 = ComputeSha256Hex(bytes.data() + rawPtr, hashLen);
                fp.valid = !fp.exeSha256.empty() && !fp.textSha256.empty();
            }
            break;
        }
    }

    return fp;
}

ProfileValidationResult ProfileValidator::Validate(
    const std::wstring& exePath,
    const ExpectedBuildFingerprint& expected) {

    ProfileValidationResult res{};
    res.actual = ComputeExecutableFingerprint(exePath);
    if (!res.actual.valid) {
        res.reason = "Failed to read executable or compute SHA-256 fingerprints.";
        return res;
    }

    const std::string dllArch = CurrentBinaryArchitecture();
    if (res.actual.architecture != dllArch || expected.architecture != dllArch) {
        res.reason = "Architecture mismatch between DLL, target executable, and profile.";
        return res;
    }

    if (res.actual.exeSha256 != expected.exeSha256) {
        res.reason = "Executable SHA-256 does not match profile.";
        return res;
    }

    if (res.actual.textSha256 != expected.textSha256) {
        res.reason = ".text section SHA-256 does not match profile.";
        return res;
    }

    res.compatible = true;
    res.reason = "Build fingerprint matches profile '" + expected.profileId + "'.";
    return res;
}

} // namespace fca::native
