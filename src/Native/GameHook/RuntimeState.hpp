#pragma once

#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstddef>
#include <cstdint>

namespace fca::native {

constexpr double kMinMultiplier = 1.0;
constexpr double kMaxMultiplier = 1000.0;

enum class CraftCategory : uint32_t {
    Workbench = 0,
    ForgeFurnace = 1,
    Industrial = 2,
    Automated = 3,
    Queue = 4,
    Count = 5
};

#if defined(_MSC_VER)
#pragma warning(push)
#pragma warning(disable : 4324) // Intentional cache-line padding for lock-free atomics.
#endif

struct alignas(64) CategoryRuntimeState {
    std::atomic<bool> enabled{false};
    std::atomic<double> multiplierOverride{0.0}; // 0.0 means "inherit global multiplier"
    std::atomic<uint64_t> callCount{0};
};

/// Lock-free atomic state read inside high-frequency detours.
/// Zero mutexes, zero allocations, zero logging on hot paths.
struct RuntimeState {
    std::atomic<bool> shuttingDown{false};
    std::atomic<bool> masterEnabled{false};
    std::atomic<bool> instantMode{false};
    std::atomic<double> globalMultiplier{1.0};
    std::atomic<uint64_t> inFlightDetours{0};
    CategoryRuntimeState categories[static_cast<size_t>(CraftCategory::Count)];

    static double SanitizeMultiplier(double value) noexcept {
        if (!std::isfinite(value) || value < kMinMultiplier) {
            return kMinMultiplier;
        }
        return (std::min)(value, kMaxMultiplier);
    }

    double GetEffectiveMultiplier(CraftCategory category) const noexcept {
        if (shuttingDown.load(std::memory_order_relaxed) ||
            !masterEnabled.load(std::memory_order_relaxed)) {
            return 1.0;
        }

        const auto idx = static_cast<size_t>(category);
        if (idx >= static_cast<size_t>(CraftCategory::Count)) {
            return 1.0;
        }

        if (!categories[idx].enabled.load(std::memory_order_relaxed)) {
            return 1.0;
        }

        const double catOverride = categories[idx].multiplierOverride.load(std::memory_order_relaxed);
        const double raw = (catOverride > 0.0) ? catOverride : globalMultiplier.load(std::memory_order_relaxed);
        return SanitizeMultiplier(raw);
    }

    bool IsInstantActive(CraftCategory category) const noexcept {
        if (shuttingDown.load(std::memory_order_relaxed) ||
            !masterEnabled.load(std::memory_order_relaxed) ||
            !instantMode.load(std::memory_order_relaxed)) {
            return false;
        }

        const auto idx = static_cast<size_t>(category);
        return idx < static_cast<size_t>(CraftCategory::Count) &&
               categories[idx].enabled.load(std::memory_order_relaxed);
    }

    void ResetToOriginal() noexcept {
        masterEnabled.store(false, std::memory_order_release);
        instantMode.store(false, std::memory_order_release);
        globalMultiplier.store(1.0, std::memory_order_release);
        for (size_t i = 0; i < static_cast<size_t>(CraftCategory::Count); ++i) {
            categories[i].enabled.store(false, std::memory_order_release);
            categories[i].multiplierOverride.store(0.0, std::memory_order_release);
        }
    }
};

#if defined(_MSC_VER)
#pragma warning(pop)
#endif

/// RAII drain counter incremented on every detour entry and decremented on exit.
struct InFlightGuard {
    std::atomic<uint64_t>& counter;
    explicit InFlightGuard(std::atomic<uint64_t>& c) noexcept : counter(c) {
        counter.fetch_add(1, std::memory_order_acq_rel);
    }
    ~InFlightGuard() noexcept {
        counter.fetch_sub(1, std::memory_order_acq_rel);
    }
    InFlightGuard(const InFlightGuard&) = delete;
    InFlightGuard& operator=(const InFlightGuard&) = delete;
};

} // namespace fca::native
