#include "NativeLogger.hpp"

#include <Windows.h>
#include <deque>
#include <mutex>

namespace fca::native {

namespace {
constexpr size_t kMaxEntries = 1024;
std::mutex g_logMutex;
std::deque<NativeLogEntry> g_logRing;
} // namespace

NativeLogger& NativeLogger::Instance() {
    static NativeLogger instance;
    return instance;
}

void NativeLogger::Log(LogLevel level, const char* source, const char* message) {
    NativeLogEntry entry;
    entry.timestampMs = GetTickCount64();
    entry.level = level;
    entry.source = source ? source : "";
    entry.message = message ? message : "";

    {
        std::lock_guard<std::mutex> lock(g_logMutex);
        if (g_logRing.size() >= kMaxEntries) {
            g_logRing.pop_front();
        }
        g_logRing.push_back(std::move(entry));
    }

#ifdef _DEBUG
    OutputDebugStringA("[FCA] ");
    OutputDebugStringA(source ? source : "");
    OutputDebugStringA(": ");
    OutputDebugStringA(message ? message : "");
    OutputDebugStringA("\n");
#endif
}

void NativeLogger::Info(const char* source, const char* message) {
    Log(LogLevel::Info, source, message);
}

void NativeLogger::Warning(const char* source, const char* message) {
    Log(LogLevel::Warning, source, message);
}

void NativeLogger::Error(const char* source, const char* message) {
    Log(LogLevel::Error, source, message);
}

void NativeLogger::Debug(const char* source, const char* message) {
    Log(LogLevel::Debug, source, message);
}

std::vector<NativeLogEntry> NativeLogger::Snapshot() const {
    std::lock_guard<std::mutex> lock(g_logMutex);
    return std::vector<NativeLogEntry>(g_logRing.begin(), g_logRing.end());
}

void NativeLogger::Clear() {
    std::lock_guard<std::mutex> lock(g_logMutex);
    g_logRing.clear();
}

} // namespace fca::native
