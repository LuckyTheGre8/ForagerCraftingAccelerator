include(FetchContent)

# Supports offline vendored copy via -DFCA_MINHOOK_DIR=<path>
set(FCA_MINHOOK_DIR "" CACHE PATH "Optional local path to vendored MinHook source directory")

if(FCA_MINHOOK_DIR AND EXISTS "${FCA_MINHOOK_DIR}/CMakeLists.txt")
    message(STATUS "Using local MinHook source: ${FCA_MINHOOK_DIR}")
    add_subdirectory("${FCA_MINHOOK_DIR}" "${CMAKE_BINARY_DIR}/minhook-build" EXCLUDE_FROM_ALL)
else()
    FetchContent_Declare(
        minhook
        GIT_REPOSITORY https://github.com/TsudaKageyu/minhook.git
        GIT_TAG        v1.3.3
        GIT_SHALLOW    TRUE
    )
    FetchContent_MakeAvailable(minhook)
endif()
