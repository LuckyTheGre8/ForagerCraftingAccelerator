#include "HookManager.hpp"
#include "RuntimeState.hpp"
#include "../IPC/IpcServer.hpp"
#include "../RuntimeAnalysis/ModuleBounds.hpp"
#include "../RuntimeAnalysis/NativeLogger.hpp"
#include "../RuntimeAnalysis/ProfileValidator.hpp"

#include <Windows.h>
#include <atomic>
#include <cmath>
#include <cstdlib>
#include <cstring>
#include <sstream>
#include <string>

namespace {

HMODULE g_hModule = nullptr;
fca::native::RuntimeState g_runtimeState;
fca::native::HookManager g_hookManager;
fca::native::IpcServer g_ipcServer;
std::atomic<bool> g_stopIpc{false};
fca::native::RuntimeBuildFingerprint g_fingerprint{};
fca::native::ModulePeInfo g_mainModule{};

std::string EscapeJson(const std::string& input) {
    std::string out;
    out.reserve(input.size() + 8);
    for (char c : input) {
        if (c == '\\' || c == '"') {
            out.push_back('\\');
            out.push_back(c);
        } else if (c == '\n') {
            out += "\\n";
        } else if (c == '\r') {
            out += "\\r";
        } else {
            out.push_back(c);
        }
    }
    return out;
}

bool TryExtractStringField(const std::string& json, const char* key, std::string& out) {
    const std::string needle = std::string("\"") + key + "\"";
    size_t pos = json.find(needle);
    if (pos == std::string::npos) return false;
    pos = json.find(':', pos + needle.size());
    if (pos == std::string::npos) return false;
    pos = json.find('"', pos + 1);
    if (pos == std::string::npos) return false;
    size_t end = json.find('"', pos + 1);
    if (end == std::string::npos) return false;
    out = json.substr(pos + 1, end - pos - 1);
    return true;
}

bool TryExtractInt64Field(const std::string& json, const char* key, int64_t& out) {
    const std::string needle = std::string("\"") + key + "\"";
    size_t pos = json.find(needle);
    if (pos == std::string::npos) return false;
    pos = json.find(':', pos + needle.size());
    if (pos == std::string::npos) return false;
    ++pos;
    while (pos < json.size() && (json[pos] == ' ' || json[pos] == '\t')) ++pos;
    char* endPtr = nullptr;
    long long val = std::strtoll(json.c_str() + pos, &endPtr, 10);
    if (endPtr == json.c_str() + pos) return false;
    out = static_cast<int64_t>(val);
    return true;
}

bool TryExtractDoubleField(const std::string& json, const char* key, double& out) {
    const std::string needle = std::string("\"") + key + "\"";
    size_t pos = json.find(needle);
    if (pos == std::string::npos) return false;
    pos = json.find(':', pos + needle.size());
    if (pos == std::string::npos) return false;
    ++pos;
    while (pos < json.size() && (json[pos] == ' ' || json[pos] == '\t')) ++pos;
    char* endPtr = nullptr;
    double val = std::strtod(json.c_str() + pos, &endPtr);
    if (endPtr == json.c_str() + pos || !std::isfinite(val)) return false;
    out = val;
    return true;
}

bool TryExtractBoolField(const std::string& json, const char* key, bool& out) {
    const std::string needle = std::string("\"") + key + "\"";
    size_t pos = json.find(needle);
    if (pos == std::string::npos) return false;
    pos = json.find(':', pos + needle.size());
    if (pos == std::string::npos) return false;
    ++pos;
    while (pos < json.size() && (json[pos] == ' ' || json[pos] == '\t')) ++pos;
    if (json.compare(pos, 4, "true") == 0) {
        out = true;
        return true;
    }
    if (json.compare(pos, 5, "false") == 0) {
        out = false;
        return true;
    }
    return false;
}

std::string MakeResponse(
    int64_t reqId,
    const std::string& command,
    bool success,
    const std::string& errorCode,
    const std::string& errorMessage,
    const std::string& payloadJson) {

    std::ostringstream oss;
    oss << "{\"requestId\":" << reqId
        << ",\"command\":\"" << EscapeJson(command) << "\""
        << ",\"pid\":" << GetCurrentProcessId()
        << ",\"fingerprint\":\"" << EscapeJson(g_fingerprint.exeSha256) << "\""
        << ",\"success\":" << (success ? "true" : "false")
        << ",\"errorCode\":\"" << EscapeJson(errorCode) << "\""
        << ",\"errorMessage\":\"" << EscapeJson(errorMessage) << "\""
        << ",\"payload\":" << payloadJson << "}";
    return oss.str();
}

const char* CategoryToString(fca::native::CraftCategory cat) {
    switch (cat) {
        case fca::native::CraftCategory::Workbench:    return "Workbench";
        case fca::native::CraftCategory::ForgeFurnace: return "ForgeFurnace";
        case fca::native::CraftCategory::Industrial:   return "Industrial";
        case fca::native::CraftCategory::Automated:    return "Automated";
        case fca::native::CraftCategory::Queue:        return "Queue";
        default:                                       return "Unknown";
    }
}

bool TryParseCategory(const std::string& name, fca::native::CraftCategory& out) {
    if (name == "Workbench")    { out = fca::native::CraftCategory::Workbench; return true; }
    if (name == "ForgeFurnace") { out = fca::native::CraftCategory::ForgeFurnace; return true; }
    if (name == "Industrial")   { out = fca::native::CraftCategory::Industrial; return true; }
    if (name == "Automated")    { out = fca::native::CraftCategory::Automated; return true; }
    if (name == "Queue")        { out = fca::native::CraftCategory::Queue; return true; }
    return false;
}

std::string HandleIpcMessage(const std::string& reqJson, bool& outShutdownRequested) {
    outShutdownRequested = false;

    int64_t reqId = 0;
    TryExtractInt64Field(reqJson, "requestId", reqId);

    std::string command;
    if (!TryExtractStringField(reqJson, "command", command)) {
        return MakeResponse(reqId, "INVALID", false, "BAD_REQUEST", "Missing command field.", "{}");
    }

    if (command == "HELLO") {
        std::ostringstream payload;
        payload << "{\"protocolVersion\":1"
                << ",\"dllArch\":\"" << fca::native::ProfileValidator::CurrentBinaryArchitecture() << "\""
                << ",\"targetPid\":" << GetCurrentProcessId()
                << ",\"exeSha256\":\"" << EscapeJson(g_fingerprint.exeSha256) << "\""
                << ",\"textSha256\":\"" << EscapeJson(g_fingerprint.textSha256) << "\""
                << ",\"profileId\":\"\""
                << ",\"compatible\":false}";
        return MakeResponse(reqId, command, true, "", "", payload.str());
    }

    if (command == "GET_STATUS") {
        std::ostringstream payload;
        payload << "{\"masterEnabled\":" << (g_runtimeState.masterEnabled.load() ? "true" : "false")
                << ",\"globalMultiplier\":" << g_runtimeState.globalMultiplier.load()
                << ",\"instantMode\":" << (g_runtimeState.instantMode.load() ? "true" : "false")
                << ",\"hooksInstalled\":" << g_hookManager.InstalledCount()
                << ",\"categories\":[";
        for (size_t i = 0; i < static_cast<size_t>(fca::native::CraftCategory::Count); ++i) {
            if (i > 0) payload << ",";
            const auto cat = static_cast<fca::native::CraftCategory>(i);
            const auto& cs = g_runtimeState.categories[i];
            const double ov = cs.multiplierOverride.load();
            payload << "{\"category\":\"" << CategoryToString(cat) << "\""
                    << ",\"enabled\":" << (cs.enabled.load() ? "true" : "false")
                    << ",\"multiplier\":";
            if (ov > 0.0) payload << ov; else payload << "null";
            payload << ",\"effectiveMultiplier\":" << g_runtimeState.GetEffectiveMultiplier(cat)
                    << ",\"callCount\":" << cs.callCount.load() << "}";
        }
        payload << "]}";
        return MakeResponse(reqId, command, true, "", "", payload.str());
    }

    if (command == "SET_CATEGORY_MULTIPLIER") {
        std::string catName;
        fca::native::CraftCategory cat{};
        if (!TryExtractStringField(reqJson, "category", catName) || !TryParseCategory(catName, cat)) {
            return MakeResponse(reqId, command, false, "INVALID_CATEGORY", "Unknown crafting category.", "{}");
        }
        bool enabled = false;
        if (!TryExtractBoolField(reqJson, "enabled", enabled)) {
            return MakeResponse(reqId, command, false, "INVALID_PAYLOAD", "Missing boolean enabled field.", "{}");
        }

        double overrideMult = 0.0;
        double candidate = 0.0;
        if (TryExtractDoubleField(reqJson, "multiplier", candidate)) {
            if (candidate < fca::native::kMinMultiplier || candidate > fca::native::kMaxMultiplier) {
                return MakeResponse(reqId, command, false, "INVALID_MULTIPLIER",
                    "Category multiplier must be finite and within [1.0, 1000.0].", "{}");
            }
            overrideMult = candidate;
        }

        const auto idx = static_cast<size_t>(cat);
        g_runtimeState.categories[idx].enabled.store(enabled, std::memory_order_release);
        g_runtimeState.categories[idx].multiplierOverride.store(overrideMult, std::memory_order_release);

        std::ostringstream payload;
        payload << "{\"category\":\"" << CategoryToString(cat) << "\""
                << ",\"enabled\":" << (enabled ? "true" : "false")
                << ",\"effectiveMultiplier\":" << g_runtimeState.GetEffectiveMultiplier(cat) << "}";
        return MakeResponse(reqId, command, true, "", "", payload.str());
    }

    if (command == "SET_MULTIPLIER") {
        double mult = 0.0;
        if (!TryExtractDoubleField(reqJson, "multiplier", mult) ||
            mult < fca::native::kMinMultiplier || mult > fca::native::kMaxMultiplier) {
            return MakeResponse(reqId, command, false, "INVALID_MULTIPLIER",
                "Multiplier must be finite and within [1.0, 1000.0].", "{}");
        }
        g_runtimeState.globalMultiplier.store(mult, std::memory_order_release);
        std::ostringstream payload;
        payload << "{\"appliedMultiplier\":" << mult << "}";
        return MakeResponse(reqId, command, true, "", "", payload.str());
    }

    if (command == "SET_INSTANT_MODE") {
        bool enabled = false;
        if (!TryExtractBoolField(reqJson, "enabled", enabled)) {
            return MakeResponse(reqId, command, false, "INVALID_PAYLOAD", "Missing boolean enabled field.", "{}");
        }
        g_runtimeState.instantMode.store(enabled, std::memory_order_release);
        std::ostringstream payload;
        payload << "{\"instantMode\":" << (enabled ? "true" : "false") << "}";
        return MakeResponse(reqId, command, true, "", "", payload.str());
    }

    if (command == "ENABLE_HOOK") {
        return MakeResponse(reqId, command, false, "NO_VERIFIED_HOOKS",
            "No hooks are marked verified for this build yet (Phase 4 pending).",
            "{\"enabledHooks\":[],\"failedHooks\":[]}");
    }

    if (command == "DISABLE_HOOK") {
        g_hookManager.DisableAll();
        g_runtimeState.masterEnabled.store(false, std::memory_order_release);
        return MakeResponse(reqId, command, true, "", "", "{\"disabledHooks\":[]}");
    }

    if (command == "GET_HOOK_STATUS") {
        const auto hooks = g_hookManager.Snapshot();
        std::ostringstream payload;
        payload << "{\"hooks\":[";
        for (size_t i = 0; i < hooks.size(); ++i) {
            if (i > 0) payload << ",";
            const auto& h = hooks[i];
            std::ostringstream rvaHex;
            rvaHex << "0x" << std::hex << std::uppercase << h.rva;
            payload << "{\"id\":\"" << EscapeJson(h.id) << "\""
                    << ",\"category\":\"" << EscapeJson(h.category) << "\""
                    << ",\"rva\":\"" << rvaHex.str() << "\""
                    << ",\"signatureStatus\":\"" << EscapeJson(h.signatureStatus) << "\""
                    << ",\"active\":" << (h.enabled ? "true" : "false")
                    << ",\"callCount\":0"
                    << ",\"timerModel\":\"" << EscapeJson(h.timerModel) << "\"}";
        }
        payload << "]}";
        return MakeResponse(reqId, command, true, "", "", payload.str());
    }

    if (command == "RESTORE") {
        g_hookManager.DisableAll();
        g_runtimeState.ResetToOriginal();
        return MakeResponse(reqId, command, true, "", "", "{\"restored\":true}");
    }

    if (command == "SHUTDOWN") {
        // Ordered unload drain barrier (INSTRUCTIONS.md §5.3).
        g_runtimeState.shuttingDown.store(true, std::memory_order_release);
        g_runtimeState.ResetToOriginal();
        g_hookManager.DisableAll();
        outShutdownRequested = true;
        return MakeResponse(reqId, command, true, "", "", "{\"unloading\":true}");
    }

    return MakeResponse(reqId, command, false, "UNKNOWN_COMMAND", "Unsupported IPC command.", "{}");
}

DWORD WINAPI WorkerThreadProc(LPVOID) {
    g_mainModule = fca::native::ModuleBoundsResolver::ResolveMainModule();
    if (g_mainModule.valid && !g_mainModule.modulePath.empty()) {
        g_fingerprint = fca::native::ProfileValidator::ComputeExecutableFingerprint(g_mainModule.modulePath);
    }

    g_hookManager.Initialize();
    fca::native::NativeLogger::Instance().Info("DllMain", "ForagerHook worker initialized.");

    g_ipcServer.Run(GetCurrentProcessId(), HandleIpcMessage, g_stopIpc);

    // Wait for any in-flight detours to drain before unloading DLL pages.
    constexpr DWORD kMaxDrainMs = 3000;
    DWORD waited = 0;
    while (g_runtimeState.inFlightDetours.load(std::memory_order_acquire) > 0 && waited < kMaxDrainMs) {
        Sleep(5);
        waited += 5;
    }

    if (g_runtimeState.inFlightDetours.load(std::memory_order_acquire) > 0) {
        // Keep DLL pinned rather than crashing host process mid-instruction.
        fca::native::NativeLogger::Instance().Warning("DllMain", "Drain timeout; keeping DLL pinned.");
        return 0;
    }

    Sleep(100); // Quiescence margin for trampoline epilogues.
    g_hookManager.Shutdown();
    FreeLibraryAndExitThread(g_hModule, 0);
}

} // namespace

BOOL APIENTRY DllMain(HMODULE hModule, DWORD reason, LPVOID reserved) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(hModule);
        g_hModule = hModule;
        HANDLE hThread = CreateThread(nullptr, 0, WorkerThreadProc, nullptr, 0, nullptr);
        if (hThread) {
            CloseHandle(hThread);
        }
    } else if (reason == DLL_PROCESS_DETACH && reserved == nullptr) {
        g_stopIpc.store(true, std::memory_order_release);
        g_ipcServer.SignalStop();
    }
    return TRUE;
}
