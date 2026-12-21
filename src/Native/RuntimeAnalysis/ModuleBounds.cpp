#include "ModuleBounds.hpp"

#include <Windows.h>
#include <cstring>

namespace fca::native {

ModulePeInfo ModuleBoundsResolver::ResolveMainModule() {
    return ResolveModule(nullptr);
}

ModulePeInfo ModuleBoundsResolver::ResolveModule(const wchar_t* moduleName) {
    ModulePeInfo info{};
    HMODULE hMod = GetModuleHandleW(moduleName);
    if (!hMod) {
        return info;
    }

    wchar_t pathBuf[MAX_PATH]{};
    DWORD len = GetModuleFileNameW(hMod, pathBuf, MAX_PATH);
    if (len > 0 && len < MAX_PATH) {
        info.modulePath.assign(pathBuf, len);
    }

    const auto base = reinterpret_cast<uintptr_t>(hMod);
    const auto* dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(base);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE || dos->e_lfanew <= 0) {
        return info;
    }

    const auto* nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(base + static_cast<uintptr_t>(dos->e_lfanew));
    if (nt->Signature != IMAGE_NT_SIGNATURE) {
        return info;
    }

    info.base = base;
    info.machine = nt->FileHeader.Machine;
    info.timeDateStamp = nt->FileHeader.TimeDateStamp;
    info.sizeOfImage = nt->OptionalHeader.SizeOfImage;
    info.textSection = FindSection(base, ".text");
    info.valid = true;
    return info;
}

SectionBounds ModuleBoundsResolver::FindSection(uintptr_t moduleBase, const char* sectionName) {
    SectionBounds bounds{};
    if (!moduleBase || !sectionName) {
        return bounds;
    }

    const auto* dos = reinterpret_cast<const IMAGE_DOS_HEADER*>(moduleBase);
    if (dos->e_magic != IMAGE_DOS_SIGNATURE || dos->e_lfanew <= 0) {
        return bounds;
    }

    const auto* nt = reinterpret_cast<const IMAGE_NT_HEADERS*>(moduleBase + static_cast<uintptr_t>(dos->e_lfanew));
    if (nt->Signature != IMAGE_NT_SIGNATURE) {
        return bounds;
    }

    const IMAGE_SECTION_HEADER* section = IMAGE_FIRST_SECTION(nt);
    for (WORD i = 0; i < nt->FileHeader.NumberOfSections; ++i, ++section) {
        char nameBuf[9]{};
        std::memcpy(nameBuf, section->Name, 8);
        if (std::strcmp(nameBuf, sectionName) == 0) {
            const size_t size = section->Misc.VirtualSize > 0
                ? static_cast<size_t>(section->Misc.VirtualSize)
                : static_cast<size_t>(section->SizeOfRawData);
            bounds.start = moduleBase + static_cast<uintptr_t>(section->VirtualAddress);
            bounds.size = size;
            bounds.rva = section->VirtualAddress;
            bounds.valid = size > 0;
            return bounds;
        }
    }

    return bounds;
}

} // namespace fca::native
