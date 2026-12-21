#pragma once

#include <cstdint>
#include <string>
#include <vector>

namespace fca::native {

enum class LogLevel : uint8_t {
    Trace = 0,
    Debug = 1,
    Info = 2,
    Warning = 3,
    Error = 4
};

struct NativeLogEntry {
    uint64_t timestampMs = 0;
    LogLevel level = LogLevel::Info;
    std::string source;
    std::string message;
};

/// Lightweight thread-safe ring-buffer logger.
/// MUST NOT be called from high-frequency game hook hot paths.
class NativeLogger {
public:
    static NativeLogger& Instance();

    void Log(LogLevel level, const char* source, const char* message);
    void Info(const char* source, const char* message);
    void Warning(const char* source, const char* message);
    void Error(const char* source, const char* message);
    void Debug(const char* source, const char* message);

    std::vector<NativeLogEntry> Snapshot() const;
    void Clear();

private:
    NativeLogger() = default;
};

} // namespace fca::native
