#!/system/bin/sh
echo "=== FILES ==="
ls -la /system/app/ElenxWallpaper/ElenxWallpaper.apk /system/etc/init.sh /data/system/elenx_wp_done /data/system/elenx_opt_done 2>&1
echo "=== ANIM ==="
echo "window=$(settings get global window_animation_scale)"
echo "transition=$(settings get global transition_animation_scale)"
echo "animator=$(settings get global animator_duration_scale)"
echo "=== DISABLED_PKGS ==="
pm list packages -d
echo "=== FPS_PROPS ==="
getprop | grep -i -E 'fps|max_fps|vsync'
echo "=== WALLPAPER ==="
dumpsys wallpaper | grep -E 'mWallpaperComponent|mWidth|mHeight'
echo "=== SCREENCAP ==="
screencap -p /data/local/tmp/opt_cold_a.png
sleep 2
screencap -p /data/local/tmp/opt_cold_b.png
echo "=== DONE ==="
