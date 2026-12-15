package com.elenx.wallpaper;

import android.content.ComponentName;
import android.os.IBinder;
import java.lang.reflect.Method;

public class SetWallpaperCli {
    public static void main(String[] args) {
        try {
            String pkg = args.length > 0 ? args[0] : "com.elenx.wallpaper";
            String cls = args.length > 1 ? args[1] : "com.elenx.wallpaper.ElenxWallpaperService";
            ComponentName cn = new ComponentName(pkg, cls);

            Class<?> smClass = Class.forName("android.os.ServiceManager");
            Method getService = smClass.getMethod("getService", String.class);
            IBinder binder = (IBinder) getService.invoke(null, "wallpaper");

            Class<?> stubClass = Class.forName("android.app.IWallpaperManager$Stub");
            Method asInterface = stubClass.getMethod("asInterface", IBinder.class);
            Object wm = asInterface.invoke(null, binder);

            try {
                Method m = wm.getClass().getMethod("setWallpaperComponent", ComponentName.class);
                m.invoke(wm, cn);
                System.out.println("APPLIED via setWallpaperComponent: " + cn.flattenToString());
                return;
            } catch (Throwable t) {
                t.printStackTrace();
            }

            try {
                Method m = wm.getClass().getMethod("setWallpaperComponentChecked", ComponentName.class, String.class, int.class);
                m.invoke(wm, cn, "root", 0);
                System.out.println("APPLIED via setWallpaperComponentChecked: " + cn.flattenToString());
            } catch (Throwable t) {
                t.printStackTrace();
            }
        } catch (Throwable t) {
            t.printStackTrace();
        }
    }
}
