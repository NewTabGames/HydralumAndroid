// MonoMod's helper library (inside MonoMod.Core.dll) takes these four functions from Android's libc, which only has them
// since Android 11. Without them no patch works, so neither menu loads. libmain loads this library first on older phones.
#include <unwind.h>

// Makes the linker take them from the NDK's libunwind
__attribute__((used, visibility("hidden"))) void *const unwind_functions[] = {
        reinterpret_cast<void *>(&_Unwind_RaiseException),
        reinterpret_cast<void *>(&_Unwind_GetLanguageSpecificData),
        reinterpret_cast<void *>(&_Unwind_SetIP),
        reinterpret_cast<void *>(&_Unwind_SetGR),
};
