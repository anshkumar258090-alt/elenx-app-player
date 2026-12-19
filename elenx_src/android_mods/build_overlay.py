import os, subprocess
from PIL import Image

base = r'c:\Users\MAXXXX\Downloads\Clone bluestck\Elenx Emulator\wp_overlay'
ks = r'c:\Users\MAXXXX\Downloads\Clone bluestck\Elenx Emulator\wp_app\build\elenx.keystore'
gif_src = r'c:\Users\MAXXXX\Downloads\Clone bluestck\Convert to GIF project - 16 November 2026 at 16.14.33 (4).gif'
bt = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\build-tools\29.0.2')
aj = os.path.expandvars(r'%LOCALAPPDATA%\Android\Sdk\platforms\android-29\android.jar')

for d in ['res/values', 'res/drawable-nodpi', 'res/drawable-sw600dp-nodpi', 'res/drawable-sw720dp-nodpi', 'build']:
    os.makedirs(os.path.join(base, d), exist_ok=True)

with open(os.path.join(base, 'AndroidManifest.xml'), 'w', encoding='utf-8') as f:
    f.write('''<?xml version="1.0" encoding="utf-8"?>
<manifest xmlns:android="http://schemas.android.com/apk/res/android"
    package="com.elenx.wallpaper.overlay"
    android:versionCode="2"
    android:versionName="2.0">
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
with Image.open(gif_src) as im:
    im.seek(0)
    img = im.convert('RGB').resize((W, H), Image.LANCZOS)

for d in ['res/drawable-nodpi', 'res/drawable-sw600dp-nodpi', 'res/drawable-sw720dp-nodpi']:
    img.save(os.path.join(base, d, 'default_wallpaper.png'), 'PNG')

thumb_dst = r'c:\Users\MAXXXX\Downloads\Clone bluestck\Elenx Emulator\wp_app\res\drawable-nodpi\ic_elenx_wp.png'
img.resize((512, 288), Image.LANCZOS).save(thumb_dst, 'PNG')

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
