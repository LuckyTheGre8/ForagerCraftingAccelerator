cmake_minimum_required(VERSION 3.24)
project(ForagerCraftingAcceleratorNative LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

if(NOT WIN32)
    message(FATAL_ERROR "Forager Crafting Accelerator native components target Windows only.")
endif()

if(CMAKE_SIZEOF_VOID_P EQUAL 4)
    set(FCA_ARCH "x86")
elseif(CMAKE_SIZEOF_VOID_P EQUAL 8)
    set(FCA_ARCH "x64")
else()
    message(FATAL_ERROR "Unsupported pointer width: ${CMAKE_SIZEOF_VOID_P}")
endif()

message(STATUS "Configuring native build for architecture: ${FCA_ARCH}")

option(FCA_BUILD_TESTS "Build native unit tests (Native.Tests)" ON)
option(FCA_BUILD_TOOLS "Build native diagnostic tools" ON)

if(MSVC)
    add_compile_options(/W4 /permissive- /utf-8 /EHsc)
    add_compile_definitions(WIN32_LEAN_AND_MEAN NOMINMAX UNICODE _UNICODE)
endif()

set(FCA_NATIVE_OUTPUT_DIR "${CMAKE_BINARY_DIR}/bin/${FCA_ARCH}")
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "${FCA_NATIVE_OUTPUT_DIR}")
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY "${FCA_NATIVE_OUTPUT_DIR}")
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/lib/${FCA_ARCH}")

add_subdirectory(MinHook)

add_library(fca_native_core STATIC
    RuntimeAnalysis/NativeLogger.cpp
    RuntimeAnalysis/ModuleBounds.cpp
    RuntimeAnalysis/ProfileValidator.cpp
    SignatureScanner/SignatureScanner.cpp
    GameHook/HookManager.cpp
    IPC/IpcServer.cpp
    TimerHooks/PrototypeHook.cpp
)
target_include_directories(fca_native_core PUBLIC "${CMAKE_CURRENT_SOURCE_DIR}")
target_link_libraries(fca_native_core PUBLIC minhook bcrypt advapi32)

add_library(ForagerHook SHARED
    GameHook/DllMain.cpp
)
set_target_properties(ForagerHook PROPERTIES OUTPUT_NAME "ForagerHook.${FCA_ARCH}")
target_link_libraries(ForagerHook PRIVATE fca_native_core)

add_executable(Injector
    Injector/InjectorMain.cpp
)
set_target_properties(Injector PROPERTIES OUTPUT_NAME "Injector.${FCA_ARCH}")

if(FCA_BUILD_TOOLS)
    add_executable(FcaDiag
        "${CMAKE_CURRENT_SOURCE_DIR}/../../tools/diagnostics/FcaDiag.cpp"
    )
    set_target_properties(FcaDiag PROPERTIES OUTPUT_NAME "FcaDiag.${FCA_ARCH}")
    target_link_libraries(FcaDiag PRIVATE fca_native_core)
endif()

if(FCA_BUILD_TESTS)
    enable_testing()
    add_executable(NativeTests
        "${CMAKE_CURRENT_SOURCE_DIR}/../../tests/Native.Tests/NativeTests.cpp"
    )
    set_target_properties(NativeTests PROPERTIES OUTPUT_NAME "NativeTests.${FCA_ARCH}")
    target_link_libraries(NativeTests PRIVATE fca_native_core)
    add_test(NAME NativeTests COMMAND NativeTests)
endif()
