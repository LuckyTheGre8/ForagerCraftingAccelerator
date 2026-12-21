#include "PrototypeHook.hpp"
#include "../SignatureScanner/SignatureScanner.hpp"

namespace fca::native {

HookInstallReport PrototypeHookInstaller::TryInstall(
    const ModulePeInfo& mainModule,
    HookManager& hookManager,
    const HookDescriptor& desc,
    void* detour,
    void** outOriginal) {

    HookInstallReport report{};
    if (!desc.verified) {
        report.status = "SKIPPED_UNVERIFIED";
        return report;
    }

    if (!mainModule.valid || !mainModule.textSection.valid) {
        report.status = "INVALID_MODULE";
        return report;
    }

    const SignatureScanResult scan = SignatureScanner::ScanSection(
        mainModule.textSection.start,
        mainModule.textSection.size,
        mainModule.base,
        desc.signature);

    if (scan.status == ScanStatus::InvalidPattern || scan.status == ScanStatus::ZeroMatches) {
        report.status = "SIG_NOT_FOUND";
        return report;
    }

    if (scan.status == ScanStatus::AmbiguousMatches) {
        report.status = "SIG_AMBIGUOUS";
        return report;
    }

    if (desc.requireExactRvaMatch && scan.rva != desc.expectedRva) {
        report.status = "RVA_MISMATCH";
        report.address = scan.address;
        report.rva = scan.rva;
        return report;
    }

    if (!desc.expectedPrologueBytes.empty() &&
        !SignatureScanner::MatchesExactBytes(scan.address, desc.expectedPrologueBytes)) {
        report.status = "PROLOGUE_MISMATCH";
        report.address = scan.address;
        report.rva = scan.rva;
        return report;
    }

    if (!hookManager.RegisterHook(
            desc.id,
            desc.category,
            desc.timerModel,
            scan.address,
            scan.rva,
            detour,
            outOriginal)) {
        report.status = "MH_FAILED";
        return report;
    }

    report.installed = true;
    report.status = "INSTALLED";
    report.address = scan.address;
    report.rva = scan.rva;
    return report;
}

} // namespace fca::native
