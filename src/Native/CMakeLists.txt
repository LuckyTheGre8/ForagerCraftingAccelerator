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

if(MSVC)
    add_compile_options(/W4 /permissive- /utf-8 /EHsc)
    add_compile_definitions(WIN32_LEAN_AND_MEAN NOMINMAX UNICODE _UNICODE)
endif()

set(FCA_NATIVE_OUTPUT_DIR "${CMAKE_BINARY_DIR}/bin/${FCA_ARCH}")
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY "${FCA_NATIVE_OUTPUT_DIR}")
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY "${FCA_NATIVE_OUTPUT_DIR}")
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_BINARY_DIR}/lib/${FCA_ARCH}")

# Dependency configuration (MinHook) is included from MinHook/CMakeLists.txt (Step 5.4).
# Actual native library/executable targets (ForagerHook, Injector, Native.Tests)
# will be added in Phases 8, 12, and 15 as source files are implemented.
