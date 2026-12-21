#include "../../src/Native/GameHook/RuntimeState.hpp"
#include "../../src/Native/IPC/IpcServer.hpp"
#include "../../src/Native/SignatureScanner/SignatureScanner.hpp"
#include "../../src/Native/TimerHooks/InstantCraftGuard.hpp"
#include "../../src/Native/TimerHooks/TimerScaling.hpp"

#include <atomic>
#include <cmath>
#include <cstdint>
#include <cstdlib>
#include <iostream>
#include <limits>
#include <thread>

using namespace fca::native;

namespace {

void Require(bool condition, const char* message) {
    if (!condition) {
        std::cerr << "FAIL: " << message << "\n";
        std::exit(1);
    }
}

void TestSignatureScanner() {
    const uint8_t buf[] = {
        0x90, 0x90, 0x55, 0x89, 0xE5, 0x53, 0x11, 0x56,
        0x90, 0x90, 0x55, 0x89, 0xE5, 0x53, 0x22, 0x56
    };

    auto p1 = SignatureScanner::Parse("55 89 E5 53 11 56");
    auto r1 = SignatureScanner::ScanBuffer(buf, sizeof(buf), reinterpret_cast<uintptr_t>(buf), p1);
    Require(r1.status == ScanStatus::UniqueMatch, "Unique match expected");
    Require(r1.rva == 2, "Expected RVA == 2");

    auto p2 = SignatureScanner::Parse("55 89 E5 53 ?? 56");
    auto r2 = SignatureScanner::ScanBuffer(buf, sizeof(buf), reinterpret_cast<uintptr_t>(buf), p2);
    Require(r2.status == ScanStatus::AmbiguousMatches, "Ambiguous match expected");
    Require(r2.matchCount == 2, "Expected matchCount == 2");

    auto p3 = SignatureScanner::Parse("DE AD BE EF");
    auto r3 = SignatureScanner::ScanBuffer(buf, sizeof(buf), reinterpret_cast<uintptr_t>(buf), p3);
    Require(r3.status == ScanStatus::ZeroMatches, "Zero matches expected");

    auto p4 = SignatureScanner::Parse("22 56");
    auto r4 = SignatureScanner::ScanBuffer(buf, sizeof(buf), reinterpret_cast<uintptr_t>(buf), p4);
    Require(r4.status == ScanStatus::UniqueMatch, "Boundary unique match expected");
    Require(r4.rva == sizeof(buf) - 2, "Boundary RVA mismatch");

    auto pWild = SignatureScanner::Parse("?? ?? ??");
    Require(!pWild.valid, "All-wildcard pattern must be rejected");
}

void TestIpcHeaderValidation() {
    uint8_t hdr[kIpcHeaderSize]{};
    uint32_t len = 0;

    IpcServer::BuildHeader(hdr, 256);
    Require(IpcServer::ParseAndValidateHeader(hdr, len), "Valid header rejected");
    Require(len == 256, "Header payload length mismatch");

    hdr[0] = 0xFF;
    Require(!IpcServer::ParseAndValidateHeader(hdr, len), "Bad magic accepted");

    IpcServer::BuildHeader(hdr, 256);
    hdr[4] = 2;
    Require(!IpcServer::ParseAndValidateHeader(hdr, len), "Wrong version accepted");

    IpcServer::BuildHeader(hdr, 0);
    Require(!IpcServer::ParseAndValidateHeader(hdr, len), "Zero length accepted");

    IpcServer::BuildHeader(hdr, kIpcMaxPayloadBytes + 1);
    Require(!IpcServer::ParseAndValidateHeader(hdr, len), "Oversized length accepted");
}

void TestTimerScalingAndInstantGuard() {
    Require(RuntimeState::SanitizeMultiplier(std::numeric_limits<double>::quiet_NaN()) == 1.0, "NaN must sanitize to 1.0");
    Require(RuntimeState::SanitizeMultiplier(-10.0) == 1.0, "Negative must sanitize to 1.0");
    Require(RuntimeState::SanitizeMultiplier(50000.0) == kMaxMultiplier, "Huge must clamp to max");

    TimerScaling::FrameAlarmAccumulator acc;
    int alarm = 10;
    Require(acc.ConsumeTicks(alarm, 2.5, false) == 2, "First 2.5x tick should be 2");
    alarm -= 2;
    Require(acc.ConsumeTicks(alarm, 2.5, false) == 3, "Second 2.5x tick should be 3");
    alarm -= 3;
    Require(acc.ConsumeTicks(alarm, 1.0, true) == 5, "Instant tick should consume remaining");
    Require(acc.ConsumeTicks(0, 10.0, false) == 0, "Zero alarm should consume 0");

    InstantCraftGuard guard;
    Require(guard.TryConsumeOnce(0x1000, 1), "First consume should succeed");
    Require(!guard.TryConsumeOnce(0x1000, 1), "Duplicate consume must be blocked");
    Require(guard.TryConsumeOnce(0x2000, 1), "Different station should succeed");
    guard.BeginNewStep();
    Require(guard.TryConsumeOnce(0x1000, 1), "New step should allow consume again");
}

void TestAtomicStateConcurrency() {
    RuntimeState state;
    state.masterEnabled.store(true);
    state.categories[static_cast<size_t>(CraftCategory::Workbench)].enabled.store(true);

    std::atomic<bool> done{false};
    std::thread writer([&] {
        for (int i = 0; i < 20000; ++i) {
            state.globalMultiplier.store((i % 2 == 0) ? 2.0 : 10.0, std::memory_order_release);
            state.instantMode.store((i % 5 == 0), std::memory_order_release);
        }
        done.store(true, std::memory_order_release);
    });

    std::thread reader([&] {
        while (!done.load(std::memory_order_acquire)) {
            InFlightGuard g(state.inFlightDetours);
            double m = state.GetEffectiveMultiplier(CraftCategory::Workbench);
            Require(m >= 1.0 && m <= kMaxMultiplier, "Multiplier out of bounds under concurrency");
        }
    });

    writer.join();
    reader.join();
    Require(state.inFlightDetours.load() == 0, "In-flight counter must drain to zero");
}

} // namespace

int main() {
    TestSignatureScanner();
    TestIpcHeaderValidation();
    TestTimerScalingAndInstantGuard();
    TestAtomicStateConcurrency();
    std::cout << "Native.Tests passed (4/4).\n";
    return 0;
}
