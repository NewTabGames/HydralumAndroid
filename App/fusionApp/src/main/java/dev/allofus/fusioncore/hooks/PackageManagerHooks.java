package dev.allofus.fusioncore.hooks;
import android.content.Context;
import android.content.ContextWrapper;
import android.content.pm.PackageManager;
import android.util.Log;

public class PackageManagerHooks {
    private static final String TAG = "FusionCore";
    public static void install(Context fusionContext, Context gameContext) throws Exception {
        PackageManager manager = fusionContext.getPackageManager();
        Class<?> managerClass = Class.forName("android.app.ApplicationPackageManager");
        java.lang.reflect.Field pmField = managerClass.getDeclaredField("mPM");
        pmField.setAccessible(true);
        Class<?> threadClass = Class.forName("android.app.ActivityThread");
        // Amazon tablets have their own package manager, with no mPM to swap
        boolean standard = managerClass.isInstance(manager) && managerClass.isInstance(gameContext.getPackageManager());
        java.lang.reflect.Method shared = threadClass.getDeclaredMethod("getPackageManager");
        shared.setAccessible(true);
        Object original = standard ? pmField.get(manager) : shared.invoke(null);
        java.util.concurrent.atomic.AtomicBoolean asked = new java.util.concurrent.atomic.AtomicBoolean();
        Class<?> pmInterface = Class.forName("android.content.pm.IPackageManager");
        java.util.Set<String> fusionComponents = new java.util.HashSet<>();
        android.content.pm.PackageInfo info = manager.getPackageInfo(fusionContext.getPackageName(),
                PackageManager.GET_ACTIVITIES | PackageManager.GET_SERVICES |
                        PackageManager.GET_RECEIVERS | PackageManager.GET_PROVIDERS);
        for (android.content.pm.ComponentInfo[] components : new android.content.pm.ComponentInfo[][] {
                info.activities, info.services, info.receivers, info.providers}) {
            if (components != null) for (android.content.pm.ComponentInfo component : components) {
                fusionComponents.add(component.name);
            }
        }
        Object proxy = java.lang.reflect.Proxy.newProxyInstance(PackageManagerHooks.class.getClassLoader(),
                new Class<?>[] {pmInterface}, (object, method, args) -> {
                    asked.set(true);
                    if (method.getName().equals("setComponentEnabledSetting") && args != null &&
                            args[0] instanceof android.content.ComponentName component) {
                        boolean externalGame = component.getPackageName().equals(gameContext.getPackageName());
                        boolean missingFusion = component.getPackageName().equals(fusionContext.getPackageName()) &&
                                !fusionComponents.contains(component.getClassName());
                        if (externalGame || missingFusion) {
                            Log.d(TAG, "Skipping component enablement: " + component);
                            return null;
                        }
                    }
                    try {
                        return method.invoke(original, args);
                    } catch (java.lang.reflect.InvocationTargetException e) {
                        throw e.getCause();
                    }
                });
        java.lang.reflect.Field cachedPm = threadClass.getDeclaredField("sPackageManager");
        cachedPm.setAccessible(true);
        cachedPm.set(null, proxy);
        if (standard) {
            pmField.set(manager, proxy);
            pmField.set(gameContext.getPackageManager(), proxy);
            return;
        }
        Log.i(TAG, "Package manager: " + manager.getClass().getName());
        android.content.ComponentName own = new android.content.ComponentName(fusionContext.getPackageName(),
                "dev.allofus.fusioncore.BootstrapActivity");
        for (Context context : new Context[] {fusionContext, gameContext}) {
            try {
                renew(context, own, asked, managerClass, pmInterface, proxy);
            } catch (Exception | LinkageError e) {
                Log.w(TAG, "Could not renew the package manager", e);     // the game can still start
            }
        }
    }

    // Drops the package manager this context kept, so the next one is made with ours inside.
    // One that still goes around ours is replaced by Android's own.
    private static void renew(Context context, android.content.ComponentName own,
                              java.util.concurrent.atomic.AtomicBoolean asked, Class<?> managerClass,
                              Class<?> pmInterface, Object proxy) throws ReflectiveOperationException {
        while (context instanceof ContextWrapper wrapper) context = wrapper.getBaseContext();
        Class<?> contextClass = Class.forName("android.app.ContextImpl");
        java.lang.reflect.Field kept = contextClass.getDeclaredField("mPackageManager");
        kept.setAccessible(true);
        kept.set(context, null);
        asked.set(false);
        context.getPackageManager().getComponentEnabledSetting(own);
        if (asked.get()) return;
        java.lang.reflect.Constructor<?> maker = managerClass.getDeclaredConstructor(contextClass, pmInterface);
        maker.setAccessible(true);
        kept.set(context, maker.newInstance(context, proxy));
    }

}
