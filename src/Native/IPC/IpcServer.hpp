#pragma once

#include <atomic>
#include <cstdint>
#include <functional>
#include <string>

namespace fca::native {

constexpr uint32_t kIpcMagic = 0x46434131; // "FCA1" little-endian
constexpr uint16_t kIpcProtocolVersion = 1;
constexpr size_t kIpcHeaderSize = 12;
constexpr uint32_t kIpcMaxPayloadBytes = 65536;

using IpcRequestHandler = std::function<std::string(const std::string& jsonRequest, bool& outShutdownRequested)>;

/// Local-only Named Pipe server speaking the FCA1 length-prefixed framing protocol.
/// Restricts access to the current user SID via SDDL and never crashes on malformed frames.
class IpcServer {
public:
    IpcServer() = default;
    ~IpcServer();

    IpcServer(const IpcServer&) = delete;
    IpcServer& operator=(const IpcServer&) = delete;

    void Run(uint32_t processId, IpcRequestHandler handler, std::atomic<bool>& stopFlag);
    void SignalStop();

    static bool ParseAndValidateHeader(const uint8_t header[kIpcHeaderSize], uint32_t& outPayloadLen);
    static void BuildHeader(uint8_t header[kIpcHeaderSize], uint32_t payloadLen, uint16_t flags = 0);

private:
    void* stopEvent_ = nullptr;
};

} // namespace fca::native
