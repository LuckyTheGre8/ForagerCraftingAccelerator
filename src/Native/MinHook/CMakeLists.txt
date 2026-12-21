include(FetchContent)

# Supports offline vendored copy via -DFCA_MINHOOK_DIR=<path>
set(FCA_MINHOOK_DIR "" CACHE PATH "Optional local path to vendored MinHook source directory")

if(FCA_MINHOOK_DIR AND EXISTS "${FCA_MINHOOK_DIR}/include/MinHook.h")
    set(FCA_MINHOOK_ROOT "${FCA_MINHOOK_DIR}")
    message(STATUS "Using local MinHook source: ${FCA_MINHOOK_ROOT}")
else()
    FetchContent_Declare(
        minhook_src
        GIT_REPOSITORY https://github.com/TsudaKageyu/minhook.git
        GIT_TAG        v1.3.3
        GIT_SHALLOW    TRUE
    )
    FetchContent_Populate(minhook_src)
    set(FCA_MINHOOK_ROOT "${minhook_src_SOURCE_DIR}")
endif()

set(MINHOOK_SOURCES
    "${FCA_MINHOOK_ROOT}/src/buffer.c"
    "${FCA_MINHOOK_ROOT}/src/hook.c"
    "${FCA_MINHOOK_ROOT}/src/trampoline.c"
)

if(CMAKE_SIZEOF_VOID_P EQUAL 4)
    list(APPEND MINHOOK_SOURCES "${FCA_MINHOOK_ROOT}/src/hde/hde32.c")
else()
    list(APPEND MINHOOK_SOURCES "${FCA_MINHOOK_ROOT}/src/hde/hde64.c")
endif()

add_library(minhook STATIC ${MINHOOK_SOURCES})
target_include_directories(minhook PUBLIC "${FCA_MINHOOK_ROOT}/include")
if(MSVC)
    target_compile_options(minhook PRIVATE /W0)
endif()
