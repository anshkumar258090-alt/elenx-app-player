import hashlib, os, re, shutil, struct, subprocess

BASE = r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build'
ASSETS = os.path.join(BASE, 'elenx_assets')
BINS = os.path.join(BASE, 'staged_bins')
BACKUP = os.path.join(BASE, 'backup')
STAGE = os.path.join(BASE, 'staged_payload')
PF_SRC = r'C:\Program Files\BlueStacks_nxt'
PD_SRC = r'C:\ProgramData\BlueStacks_nxt'

OUT_DIR = r'c:\Users\MAXXXX\Downloads\Clone bluestck'
os.makedirs(OUT_DIR, exist_ok=True)
OUT_EXE = os.path.join(OUT_DIR, 'Elenx_5.22.125.1001_P64_Offline_Installer.exe')

PF_DST = os.path.join(STAGE, 'ProgramFiles')
PD_DST = os.path.join(STAGE, 'ProgramData')
ROOT_VHD = os.path.join(PD_DST, 'Engine', 'Pie64', 'Root.vhd')
FALLBACK_ROOT_VHD = os.path.join(os.path.dirname(BASE), 'test_pd', 'ProgramData', 'Engine', 'Pie64', 'Root.vhd')
if not os.path.exists(ROOT_VHD) and os.path.exists(FALLBACK_ROOT_VHD):
    os.makedirs(os.path.dirname(ROOT_VHD), exist_ok=True)
    shutil.move(FALLBACK_ROOT_VHD, ROOT_VHD)
assert os.path.exists(ROOT_VHD), f'Missing staged baked Root.vhd: {ROOT_VHD}'

# Also restore staged_bins from scratch\test_pf\ProgramFiles if present and staged_bins missing
test_pf_prog = os.path.join(os.path.dirname(BASE), 'test_pf', 'ProgramFiles')
for bin_name in ('HD-Player.exe', 'HD-MultiInstanceManager.exe'):
    dst_bin = os.path.join(BINS, bin_name)
    src_bin = os.path.join(test_pf_prog, bin_name)
    if not os.path.exists(dst_bin) and os.path.exists(src_bin):
        os.makedirs(BINS, exist_ok=True)
        shutil.copy2(src_bin, dst_bin)
assert os.path.exists(os.path.join(BINS, 'HD-Player.exe')), f'Missing {os.path.join(BINS, "HD-Player.exe")}'
assert os.path.exists(os.path.join(BINS, 'HD-MultiInstanceManager.exe')), f'Missing {os.path.join(BINS, "HD-MultiInstanceManager.exe")}'

# Remove temporary test dirs to maximize disk headroom
for tmp_dir in (os.path.join(BASE, 'test_pf'), os.path.join(os.path.dirname(BASE), 'test_pf'),
                os.path.join(os.path.dirname(BASE), 'test_pd'), os.path.join(os.path.dirname(BASE), 'inspect_payload')):
    if os.path.exists(tmp_dir):
        shutil.rmtree(tmp_dir, ignore_errors=True)
        print(f'Cleaned up temporary {tmp_dir}')

# Clean PF_DST and PD_DST except preserving PD_DST/Engine/Pie64/Root.vhd
if os.path.exists(PF_DST):
    shutil.rmtree(PF_DST)
temp_root = os.path.join(BASE, '_Root.vhd.tmp')
shutil.move(ROOT_VHD, temp_root)
if os.path.exists(PD_DST):
    shutil.rmtree(PD_DST)
os.makedirs(os.path.join(PD_DST, 'Engine', 'Pie64'), exist_ok=True)
shutil.move(temp_root, ROOT_VHD)

print('1) Staging ProgramFiles...')
shutil.copytree(PF_SRC, PF_DST)
shutil.copy2(os.path.join(BINS, 'HD-Player.exe'), os.path.join(PF_DST, 'HD-Player.exe'))
shutil.copy2(os.path.join(BINS, 'HD-MultiInstanceManager.exe'), os.path.join(PF_DST, 'HD-MultiInstanceManager.exe'))
shutil.copy2(os.path.join(ASSETS, 'ProductLogo.ico'), os.path.join(PF_DST, 'ProductLogo.ico'))
shutil.copy2(os.path.join(ASSETS, 'BlueStacks.ico'), os.path.join(PF_DST, 'Assets', 'BlueStacks.ico'))
shutil.copy2(os.path.join(ASSETS, 'BlueStacksMIM.ico'), os.path.join(PF_DST, 'Assets', 'BlueStacksMIM.ico'))
shutil.copy2(os.path.join(ASSETS, 'ProductLogo.png'), os.path.join(PF_DST, 'Assets', 'installer_logo.png'))

print('2) Staging ProgramData (clean Pie64 template + baked Root.vhd)...')
# Client\Assets
shutil.copytree(os.path.join(PD_SRC, 'Client', 'Assets'), os.path.join(PD_DST, 'Client', 'Assets'))
for fn in ('ProductLogo.ico', 'ProductLogo.png', 'BlueStacksMIM.ico', 'BlueStacksMIM.png'):
    shutil.copy2(os.path.join(ASSETS, fn), os.path.join(PD_DST, 'Client', 'Assets', fn))

# Locales (sanitize BlueStacks UI strings on RHS values without touching key names)
locales_dst = os.path.join(PD_DST, 'Locales')
shutil.copytree(os.path.join(PD_SRC, 'Locales'), locales_dst)
for fn in os.listdir(locales_dst):
    if fn.startswith('i18n.') and fn.endswith('.txt'):
        lp = os.path.join(locales_dst, fn)
        lines = open(lp, 'r', encoding='utf-8').read().splitlines(keepends=True)
        new_lines = []
        for ln in lines:
            if ' = ' in ln:
                k, v = ln.split(' = ', 1)
                v = v.replace('BlueStacks App Player', 'Elenx App Player').replace('BlueStacks 5', 'Elenx').replace('BlueStacks', 'Elenx')
                new_lines.append(k + ' = ' + v)
            else:
                new_lines.append(ln)
        open(lp, 'w', encoding='utf-8', newline='\n').writelines(new_lines)

# Engine top-level files
eng_dst = os.path.join(PD_DST, 'Engine')
for fn in ('AppImagePreference.json', 'CloudInstanceSettings.json', 'cdn_cached_apis.json', 'grm_metadata.json', 'requirements.json', 'translations.json'):
    sp = os.path.join(PD_SRC, 'Engine', fn)
    if os.path.exists(sp):
        shutil.copy2(sp, os.path.join(eng_dst, fn))

def rebrand_cfg(src_p, dst_p):
    txt = open(src_p, 'r', encoding='utf-8').read()
    txt = txt.replace('DesktopShortcutFileName = BlueStacks 5.lnk', 'DesktopShortcutFileName = Elenx.lnk')
    txt = txt.replace('ControlPanelDisplayName = BlueStacks 5', 'ControlPanelDisplayName = Elenx App Player')
    open(dst_p, 'w', encoding='utf-8', newline='\n').write(txt)

rebrand_cfg(os.path.join(PD_SRC, 'Engine', 'Oem.cfg'), os.path.join(eng_dst, 'Oem.cfg'))

# Engine\Manager (BstkGlobal.xml.in only)
os.makedirs(os.path.join(eng_dst, 'Manager'), exist_ok=True)
shutil.copy2(os.path.join(PD_SRC, 'Engine', 'Manager', 'BstkGlobal.xml.in'), os.path.join(eng_dst, 'Manager', 'BstkGlobal.xml.in'))

# Engine\UserData
ud_dst = os.path.join(eng_dst, 'UserData')
os.makedirs(os.path.join(ud_dst, 'SharedFolder'), exist_ok=True)
os.makedirs(os.path.join(ud_dst, 'InputMapper', 'UserFiles'), exist_ok=True)
os.makedirs(os.path.join(ud_dst, 'InputMapper', 'UserScripts'), exist_ok=True)
keep_im = {
    'com.dts.freefireth.cfg',
    'com.dts.freefiremax.cfg',
    'com.garena.game.ffi.cfg',
    'com.uncube.launcher3.cfg',
    'gamepad.db',
}
im_src = os.path.join(PD_SRC, 'Engine', 'UserData', 'InputMapper')
for fn in sorted(keep_im):
    fp = os.path.join(im_src, fn)
    if os.path.isfile(fp):
        shutil.copy2(fp, os.path.join(ud_dst, 'InputMapper', fn))
open(os.path.join(ud_dst, 'MimMetaData.json'), 'w', encoding='utf-8', newline='\n').write('''{
    "Organization" : [
        {
            "ID" : 0,
            "Name" : "Elenx App Player",
            "IsFolder" : false,
            "ParentFolder" : -1,
            "IsOpen" : false,
            "IsVisible" : true,
            "InstanceName" : "Pie64"
        }
    ]
}
''')
open(os.path.join(ud_dst, 'Onboardings.json'), 'w', encoding='utf-8', newline='\n').write('{}\n')

# Engine\Pie64 clean template files (Root.vhd already in place)
p64_dst = os.path.join(eng_dst, 'Pie64')
shutil.copy2(os.path.join(PD_SRC, 'Engine', 'Pie64', 'Data_orig.vhdx'), os.path.join(p64_dst, 'Data_orig.vhdx'))
shutil.copy2(os.path.join(PD_SRC, 'Engine', 'Pie64', 'fastboot.vdi'), os.path.join(p64_dst, 'fastboot.vdi'))
shutil.copy2(os.path.join(PD_SRC, 'Engine', 'Pie64', 'Android.bstk.in'), os.path.join(p64_dst, 'Android.bstk.in'))
rebrand_cfg(os.path.join(PD_SRC, 'Engine', 'Pie64', 'oem_Pie64.cfg'), os.path.join(p64_dst, 'oem_Pie64.cfg'))
for d in ('Logs', 'AppCache', 'Flyers', 'Onboardings', 'Promotions', 'nowBux'):
    os.makedirs(os.path.join(p64_dst, d), exist_ok=True)
os.makedirs(os.path.join(PD_DST, 'Logs'), exist_ok=True)

# Sanitize bluestacks.conf (UTF-8 without BOM)
conf = open(os.path.join(BACKUP, 'bluestacks.conf'), 'r', encoding='utf-8').read()
conf_updates = {
    'bst.bluestacks_account_id': '',
    'bst.campaign_hash': '',
    'bst.enable_boot_banner': '0',
    'bst.enable_mem_dedup': '0',
    'bst.enable_programmatic_ads': '0',
    'bst.feature.ai_chat': '0',
    'bst.feature.android_ads_stats': '0',
    'bst.feature.app_install_stats': '0',
    'bst.feature.auto_upload_nowgg_moments': '0',
    'bst.feature.bluestacksX': '0',
    'bst.feature.nowbux': '0',
    'bst.feature.nowgg_cloud_upload_enabled': '0',
    'bst.feature.nowgg_login_popup': '0',
    'bst.feature.programmatic_ads': '0',
    'bst.feature.send_internal_notification_stats': '0',
    'bst.feature.send_nowbux_login_boot_stats': '0',
    'bst.feature.send_programmatic_ads_boot_stats': '0',
    'bst.feature.send_programmatic_ads_click_stats': '0',
    'bst.feature.show_gp_ads': '0',
    'bst.feature.show_guest_signin': '0',
    'bst.feature.show_moments': '0',
    'bst.feature.show_programmatic_ads_preference': '0',
    'bst.feature.usage_stats': '0',
    'bst.guid': '',
    'bst.install_date': '',
    'bst.install_id': '',
    'bst.launcher_guid': '',
    'bst.machine_id': '',
    'bst.mem_pcr_enabled': '0',
    'bst.mem_swap_enabled': '1',
    'bst.prefer_dedicated_gpu': '1',
    'bst.enable_gamepad_detection': '0',
    'bst.feature.creator_studio': '0',
    'bst.feature.live_stream': '0',
    'bst.feature.quicklaunch': '0',
    'bst.feature.show_cloud_instance': '0',
    'bst.launch_store_on_boot': '0',
    'bst.usage_stats_interval': '0',
    'bst.qt_renderer': 'Auto',
    'bst.raw_incompatible_cpu': '0',
    'bst.microphone_device': '',
    'bst.mim_win_screen': '',
    'bst.mim_win_x': '-1',
    'bst.mim_win_y': '-1',
    'bst.mim_win_height': '-1',
    'bst.status.hypervisor': '',
    'bst.status.raw_mode': '0',
    'bst.status.sse4_available': '0',
    'bst.status.ssse3_available': '0',
    'bst.system_ram': '8192',
    'bst.version_machine_id': '',
    'bst.next_vm_id': '1',
    'bst.instance.Pie64.airplane_mode_active_time': '',
    'bst.instance.Pie64.android_google_ad_id': '',
    'bst.instance.Pie64.android_id': '',
    'bst.instance.Pie64.astc_decoding_mode': 'software',
    'bst.instance.Pie64.boot_duration': '-1',
    'bst.instance.Pie64.camera_backend': 'qt',
    'bst.instance.Pie64.camera_device': 'Windows default',
    'bst.instance.Pie64.display_name': 'Elenx App Player',
    'bst.instance.Pie64.dpi': '240',
    'bst.instance.Pie64.enable_fps_display': '1',
    'bst.instance.Pie64.enable_high_fps': '1',
    'bst.instance.Pie64.enable_notifications': '0',
    'bst.instance.Pie64.enable_vsync': '0',
    'bst.instance.Pie64.fb_height': '720',
    'bst.instance.Pie64.fb_width': '1280',
    'bst.instance.Pie64.first_boot': '1',
    'bst.instance.Pie64.game_controls_enabled': '1',
    'bst.instance.Pie64.gl_win_screen': '',
    'bst.instance.Pie64.gl_win_x': '0',
    'bst.instance.Pie64.gl_win_y': '0',
    'bst.instance.Pie64.gl_win_height': '-1',
    'bst.instance.Pie64.google_account_logins': '',
    'bst.instance.Pie64.graphics_renderer': 'gl',
    'bst.instance.Pie64.macro_win_screen': '',
    'bst.instance.Pie64.macro_win_x': '-1',
    'bst.instance.Pie64.macro_win_y': '-1',
    'bst.instance.Pie64.macro_win_height': '-1',
    'bst.instance.Pie64.max_fps': '400',
    'bst.instance.Pie64.ram': '3072',
    'bst.instance.Pie64.show_nowbux_rewards_red_dot_onboarding': '0',
    'bst.instance.Pie64.status.session_id': '1',
    'bst.instance.Pie64.vulkan_supported': '1',
}
for k, v in conf_updates.items():
    pat = rf'^{re.escape(k)}="[^"]*"'
    if re.search(pat, conf, flags=re.M):
        conf = re.sub(pat, f'{k}="{v}"', conf, flags=re.M)
    else:
        if not conf.endswith('\n'):
            conf += '\n'
        conf += f'{k}="{v}"\n'
open(os.path.join(PD_DST, 'bluestacks.conf'), 'w', encoding='utf-8', newline='\n').write(conf)

# Verify no personal gmail or leaked host hardware strings remain
assert 'gmail.com' not in conf and 'id617' not in conf, 'Personal email remained in bluestacks.conf!'
assert 'OBS Virtual Camera' not in conf and 'High Definition Audio Device' not in conf, 'Host device remained in bluestacks.conf!'
assert 'gl_win_screen="HDMI"' not in conf, 'Host monitor name remained in bluestacks.conf!'
fg_built = os.path.join(BASE, 'elenx_src_repo', 'elenx_src', 'framegen_src', 'ElenxFrameGen.exe')
assert os.path.exists(fg_built), f'Missing ElenxFrameGen.exe: {fg_built}'
shutil.copy2(fg_built, os.path.join(STAGE, 'ProgramFiles', 'ElenxFrameGen.exe'))
print('Staged ElenxFrameGen.exe into ProgramFiles:', os.path.getsize(fg_built))

print('3) Building .NET 9 ElenxSetup.exe stub...')
inst_src = os.path.join(BASE, 'installer_src')
pub_dir = os.path.join(inst_src, 'publish')
subprocess.run(['dotnet', 'publish', os.path.join(inst_src, 'ElenxSetup.csproj'),
                '-c', 'Release', '-r', 'win-x64', '-o', pub_dir, '--self-contained', 'true'], check=True)
stub_exe = os.path.join(pub_dir, 'Elenx_5.22.125.1001_P64_Offline_Installer.exe')
assert os.path.exists(stub_exe), f'Missing built stub exe: {stub_exe}'

print('4) Compressing payload.7z with 7zr.exe (LZMA2)...')
if os.path.exists(OUT_EXE):
    os.remove(OUT_EXE)
payload_7z = os.path.join(BASE, 'payload.7z')
if os.path.exists(payload_7z):
    os.remove(payload_7z)
seven_zr = os.path.join(PF_SRC, '7zr.exe')
# Strong LZMA2 mx=6 with 32m dict (faster low-RAM decompression on 4 GB PCs + high compression ratio)
subprocess.run([seven_zr, 'a', '-t7z', '-m0=lzma2', '-mx=6', '-md=32m', '-mmt=on', payload_7z, 'ProgramFiles', 'ProgramData'],
               cwd=STAGE, check=True)
p_sz = os.path.getsize(payload_7z)
print(f'Compressed payload.7z: {p_sz:,} bytes')

print('5) Bundling standalone self-extracting offline installer EXE...')
shutil.copy2(stub_exe, OUT_EXE)
offset = os.path.getsize(OUT_EXE)
h_payload = hashlib.sha256()
with open(OUT_EXE, 'ab') as dst, open(payload_7z, 'rb') as src:
    while True:
        chunk = src.read(4 * 1024 * 1024)
        if not chunk:
            break
        h_payload.update(chunk)
        dst.write(chunk)
    dst.write(b'ELENX7Z1' + struct.pack('<QQ', offset, p_sz))

p_sha = h_payload.hexdigest().lower()
os.remove(payload_7z)

h_exe = hashlib.sha256()
with open(OUT_EXE, 'rb') as f:
    while True:
        c = f.read(8 * 1024 * 1024)
        if not c:
            break
        h_exe.update(c)
exe_sha = h_exe.hexdigest().lower()
final_sz = os.path.getsize(OUT_EXE)

sha_file = os.path.join(BASE, 'elenx_src_repo', 'elenx_src', 'build_scripts', 'Elenx_5.22.125.1001_P64_Offline_Installer.exe.sha256')
with open(sha_file, 'w', encoding='utf-8', newline='\n') as f:
    f.write(f'{exe_sha}  Elenx_5.22.125.1001_P64_Offline_Installer.exe\n')
    f.write(f'# payload_sha256={p_sha} offset={offset} size={p_sz}\n')

print(f'SUCCESS! Built {OUT_EXE} ({final_sz:,} bytes, payload offset={offset:,}, size={p_sz:,})')
print(f'EXE SHA256={exe_sha}')
print(f'PAYLOAD SHA256={p_sha}')
