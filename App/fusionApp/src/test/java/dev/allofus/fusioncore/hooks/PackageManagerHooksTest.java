package dev.allofus.fusioncore.hooks;

import static org.junit.Assert.*;

import android.app.Application;
import android.content.ComponentName;
import android.content.Context;
import android.content.ContextWrapper;
import android.content.pm.PackageInfo;
import android.content.pm.PackageManager;

import org.junit.*;
import org.junit.runner.RunWith;
import org.objectweb.asm.*;
import org.objectweb.asm.Type;
import org.robolectric.RobolectricTestRunner;
import org.robolectric.RuntimeEnvironment;
import org.robolectric.annotation.Config;

import java.lang.invoke.MethodHandles;
import java.lang.reflect.*;

@RunWith(RobolectricTestRunner.class)
@Config(application = Application.class)
public class PackageManagerHooksTest {
    private static Class<?> amazon;
    private Application app;
    private Context game;

    // Amazon's is a PackageManager, but not Android's own ApplicationPackageManager
    public static PackageInfo info(String name, int flags) {
        PackageInfo info = new PackageInfo();
        info.packageName = name;
        return info;
    }

    private static PackageManager amazon() throws Exception {
        if (amazon == null) {
            String self = Type.getInternalName(PackageManagerHooksTest.class), parent = Type.getInternalName(PackageManager.class);
            String signature = "(Ljava/lang/String;I)Landroid/content/pm/PackageInfo;";
            ClassWriter w = new ClassWriter(ClassWriter.COMPUTE_MAXS);
            w.visit(Opcodes.V11, Opcodes.ACC_PUBLIC, self + "Amazon", null, parent, null);
            MethodVisitor m = w.visitMethod(Opcodes.ACC_PUBLIC, "<init>", "()V", null, null);
            m.visitVarInsn(Opcodes.ALOAD, 0);
            m.visitMethodInsn(Opcodes.INVOKESPECIAL, parent, "<init>", "()V", false);
            m.visitInsn(Opcodes.RETURN);
            m.visitMaxs(0, 0);
            m = w.visitMethod(Opcodes.ACC_PUBLIC, "getPackageInfo", signature, null, null);
            m.visitVarInsn(Opcodes.ALOAD, 1);
            m.visitVarInsn(Opcodes.ILOAD, 2);
            m.visitMethodInsn(Opcodes.INVOKESTATIC, self, "info", signature, false);
            m.visitInsn(Opcodes.ARETURN);
            m.visitMaxs(0, 0);
            amazon = (Class<?>) MethodHandles.Lookup.class.getMethod("defineClass", byte[].class).invoke(MethodHandles.lookup(), (Object) w.toByteArray());
        }
        return (PackageManager) amazon.getConstructor().newInstance();
    }

    private static Field field(String owner, String name) throws Exception {
        Field f = Class.forName(owner).getDeclaredField(name);
        f.setAccessible(true);
        return f;
    }

    private static Context inner(Context c) {
        while (c instanceof ContextWrapper w) c = w.getBaseContext();
        return c;
    }

    @Before public void start() throws Exception {
        amazon = null;
        app = RuntimeEnvironment.getApplication();
        game = new ContextWrapper(app.createPackageContext(app.getPackageName(), 0));
        assertNotSame(inner(app), inner(game));
    }

    // Both contexts end up with ours, and ours leaves the game's missing parts alone
    private void works() throws Exception {
        PackageManagerHooks.install(app, game);
        Object ours = field("android.app.ActivityThread", "sPackageManager").get(null);
        assertTrue(Proxy.isProxyClass(ours.getClass()));
        for (Context c : new Context[] {app, game}) {
            assertSame(ours, field("android.app.ApplicationPackageManager", "mPM").get(c.getPackageManager()));
        }
        for (Method m : Class.forName("android.content.pm.IPackageManager").getMethods()) {
            if (!m.getName().equals("setComponentEnabledSetting")) continue;
            Object[] args = new Object[m.getParameterCount()];
            for (int i = 0; i < args.length; i++) args[i] = m.getParameterTypes()[i] == int.class ? 0 : null;
            args[0] = new ComponentName(app.getPackageName(), "only.in.the.Game");
            m.invoke(ours, args);
            return;
        }
        fail("nothing to skip");
    }

    private void onAmazon() throws Exception {
        Field kept = field("android.app.ContextImpl", "mPackageManager");
        for (Context c : new Context[] {app, game}) {
            kept.set(inner(c), amazon());
            assertSame(amazon, c.getPackageManager().getClass());
        }
        works();
    }

    @Test @Config(sdk = 29) public void amazonTablet() throws Exception { onAmazon(); }
    @Test @Config(sdk = 34) public void newerAmazonTablet() throws Exception { onAmazon(); }
    @Test @Config(sdk = 29) public void otherOldPhones() throws Exception { works(); }
    @Test @Config(sdk = 34) public void otherPhones() throws Exception { works(); }
}
