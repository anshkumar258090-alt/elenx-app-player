import os, math, subprocess, shutil
from PIL import Image

base = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\wp_overlay'
ks = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\wp_app\build\elenx.keystore'
bt = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\build-tools\29.0.2')
aj = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\platforms\android-29\android.jar')

for d in ['res/values', 'res/drawable-nodpi', 'res/drawable-sw600dp-nodpi', 'res/drawable-sw720dp-nodpi', 'build']:
    os.makedirs(os.path.join(base, d), exist_ok=True)

with open(os.path.join(base, 'AndroidManifest.xml'), 'w', encoding='utf-8') as f:
    f.write('''<?xml version="1.0" encoding="utf-8"?>
<manifest xmlns:android="http://schemas.android.com/apk/res/android"
    package="com.elenx.wallpaper.overlay"
    android:versionCode="1"
    android:versionName="1.0">
    <uses-sdk android:minSdkVersion="28" android:targetSdkVersion="28" />
    <overlay
        android:targetPackage="android"
        android:isStatic="true"
        android:priority="10" />
    <application android:label="Elenx Wallpaper Overlay" android:hasCode="false" />
</manifest>
''')

with open(os.path.join(base, 'res/values/strings.xml'), 'w', encoding='utf-8') as f:
    f.write('''<?xml version="1.0" encoding="utf-8"?>
<resources>
    <string name="default_wallpaper_component">com.elenx.wallpaper/.ElenxWallpaperService</string>
</resources>
''')

W, H = 1280, 720
img = Image.new('RGB', (W, H))
px = img.load()
for y in range(H):
    for x in range(W):
        u = (x / W * 0.4 + y / H * 0.6)
        r = int(170 * (1 - u) + 110 * u)
        g = int(179 * (1 - u) + 122 * u)
        b = int(192 * (1 - u) + 141 * u)
        wy1 = 0.56 + 0.055 * math.sin(x / W * 1.3 * 6.28318)
        if y / H > wy1:
            r, g, b = int(r * 0.8 + 185 * 0.2), int(g * 0.8 + 193 * 0.2), int(b * 0.8 + 205 * 0.2)
        wy2 = 0.72 + 0.045 * math.sin(x / W * 1.8 * 6.28318 + 2.0)
        if y / H > wy2:
            r, g, b = int(r * 0.8 + 115 * 0.2), int(g * 0.8 + 128 * 0.2), int(b * 0.8 + 148 * 0.2)
        px[x, y] = (r, g, b)

for d in ['res/drawable-nodpi', 'res/drawable-sw600dp-nodpi', 'res/drawable-sw720dp-nodpi']:
    img.save(os.path.join(base, d, 'default_wallpaper.png'), 'PNG')

aapt2 = os.path.join(bt, 'aapt2.exe')
zipalign = os.path.join(bt, 'zipalign.exe')
apksigner = os.path.join(bt, 'lib', 'apksigner.jar')

subprocess.run([aapt2, 'compile', '--dir', os.path.join(base, 'res'), '-o', os.path.join(base, 'build', 'res.zip')], check=True)
subprocess.run([aapt2, 'link', '-o', os.path.join(base, 'build', 'unsigned.apk'), '-I', aj,
                '--manifest', os.path.join(base, 'AndroidManifest.xml'), '-R', os.path.join(base, 'build', 'res.zip'),
                '--auto-add-overlay'], check=True)
subprocess.run([zipalign, '-f', '-p', '4', os.path.join(base, 'build', 'unsigned.apk'), os.path.join(base, 'build', 'aligned.apk')], check=True)
subprocess.run(['java', '-jar', apksigner, 'sign', '--ks', ks, '--ks-pass', 'pass:elenx123',
                '--out', os.path.join(base, 'build', 'ElenxWallpaperOverlay.apk'),
                os.path.join(base, 'build', 'aligned.apk')], check=True)
print('Built ElenxWallpaperOverlay.apk:', os.path.getsize(os.path.join(base, 'build', 'ElenxWallpaperOverlay.apk')))
