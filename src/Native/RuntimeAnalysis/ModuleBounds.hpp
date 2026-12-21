#pragma once

#include <cstddef>
#include <cstdint>
#include <string>

namespace fca::native {

struct SectionBounds {
    uintptr_t start = 0;
    size_t size = 0;
    uint32_t rva = 0;
    bool valid = false;
};

struct ModulePeInfo {
    uintptr_t base = 0;
    uint32_t sizeOfImage = 0;
    uint32_t timeDateStamp = 0;
    uint16_t machine = 0;
    SectionBounds textSection{};
    std::wstring modulePath;
    bool valid = false;
};

/// Resolves loaded module base, PE metadata, and executable .text section bounds safely.
class ModuleBoundsResolver {
public:
    static ModulePeInfo ResolveMainModule();
    static ModulePeInfo ResolveModule(const wchar_t* moduleName);
    static SectionBounds FindSection(uintptr_t moduleBase, const char* sectionName);
};

} // namespace fca::native
