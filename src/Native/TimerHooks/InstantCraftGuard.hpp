#pragma once

#include <cstdint>
#include <unordered_set>

namespace fca::native {

/// Ensures Instant Crafting advances a given (stationInstance, jobToken) to completion
/// AT MOST ONCE per game step — preventing duplicate items, repeated completion callbacks,
/// broken queues, and infinite loops (INSTRUCTIONS.md §2.3).
/// Intended to be called strictly from the main game thread inside verified detours.
class InstantCraftGuard {
public:
    bool TryConsumeOnce(uintptr_t instancePtr, uint64_t jobToken) {
        const JobKey key{ instancePtr, jobToken };
        if (completedThisStep_.find(key) != completedThisStep_.end()) {
            return false;
        }
        completedThisStep_.insert(key);
        return true;
    }

    void BeginNewStep() {
        completedThisStep_.clear();
    }

    size_t CountThisStep() const noexcept {
        return completedThisStep_.size();
    }

private:
    struct JobKey {
        uintptr_t instance = 0;
        uint64_t token = 0;

        bool operator==(const JobKey& other) const noexcept {
            return instance == other.instance && token == other.token;
        }
    };

    struct JobKeyHasher {
        size_t operator()(const JobKey& k) const noexcept {
            size_t h1 = std::hash<uintptr_t>{}(k.instance);
            size_t h2 = std::hash<uint64_t>{}(k.token);
            return h1 ^ (h2 + static_cast<size_t>(0x9e3779b9U) + (h1 << 6) + (h1 >> 2));
        }
    };

    std::unordered_set<JobKey, JobKeyHasher> completedThisStep_;
};

} // namespace fca::native
