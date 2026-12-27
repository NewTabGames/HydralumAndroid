cmake_minimum_required(VERSION 3.22.1)
project(unwind-compat)

# The NDK hides libunwind's functions, so a library can only use them itself. This copy shows the four that are needed.
execute_process(
        COMMAND ${CMAKE_CXX_COMPILER} --target=${CMAKE_CXX_COMPILER_TARGET} -print-file-name=libunwind.a
        OUTPUT_VARIABLE NDK_UNWIND OUTPUT_STRIP_TRAILING_WHITESPACE COMMAND_ERROR_IS_FATAL ANY)
set(VISIBLE_UNWIND ${CMAKE_CURRENT_BINARY_DIR}/libunwind-visible.a)
execute_process(
        COMMAND ${CMAKE_OBJCOPY}
        --set-symbol-visibility=_Unwind_RaiseException=default
        --set-symbol-visibility=_Unwind_GetLanguageSpecificData=default
        --set-symbol-visibility=_Unwind_SetIP=default
        --set-symbol-visibility=_Unwind_SetGR=default
        ${NDK_UNWIND} ${VISIBLE_UNWIND}
        COMMAND_ERROR_IS_FATAL ANY)

add_library(unwind-compat SHARED unwind.cpp)
target_link_libraries(unwind-compat PRIVATE ${VISIBLE_UNWIND})

# Before Android 11, RTLD_GLOBAL alone doesn't let libraries loaded later use these: the linker only looks in ones marked global
target_link_options(unwind-compat PRIVATE -Wl,-z,global)
