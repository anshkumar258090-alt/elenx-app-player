import os, re, shutil, subprocess, uuid

p1 = r'C:\ProgramData\BlueStacks_nxt\Engine\Pie64_1'
vmmgr = r'C:\Program Files\BlueStacks_nxt\BstkVMMgr.exe'

def set_uuid(disk):
    out = subprocess.check_output([vmmgr, 'internalcommands', 'sethduuid', disk], text=True)
    return re.search(r'([0-9a-fA-F-]{36})', out).group(1)

fb_u = set_uuid(p1 + r'\fastboot.vdi')
rt_u = set_uuid(p1 + r'\Root.vhd')
dt_u = set_uuid(p1 + r'\Data.vhdx')
vm_u = str(uuid.uuid4())

bstk = open(p1 + r'\Android.bstk.in', 'r', encoding='utf-8').read()
bstk = (bstk
    .replace('{4e276be3-7cd1-41c4-9ae6-979f164c42ba}', '{' + vm_u + '}')
    .replace('{20131fc8-e33c-43ec-bb32-24b184a349f7}', '{' + fb_u + '}')
    .replace('{8e0166f0-8566-4448-a32b-b7142ff58539}', '{' + rt_u + '}')
    .replace('{52439b89-88eb-4dfa-92c0-1f7bdc85fc0f}', '{' + dt_u + '}')
    .replace('@@HD_VDES_SERVICE_DLL_PATH@@', r'C:\Program Files\BlueStacks_nxt\HD-Vdes-Service.dll')
    .replace('@@BST_VM_MEMORY_SIZE@@', '3072')
    .replace('name="Pie64"', 'name="Pie64_1"'))
bstk_path = p1 + r'\Pie64_1.bstk'
open(bstk_path, 'w', encoding='utf-8', newline='\n').write(bstk)

g_path = r'C:\ProgramData\BlueStacks_nxt\Engine\Manager\BstkGlobal.xml'
g_xml = open(r'C:\ProgramData\BlueStacks_nxt\Engine\Manager\BstkGlobal.xml', 'r', encoding='utf-8').read()
entry = f'      <MachineEntry uuid="{{{vm_u}}}" src="{bstk_path}"/>\n'
if bstk_path not in g_xml:
    g_xml = g_xml.replace('</MachineRegistry>', entry + '    </MachineRegistry>')
    open(g_path, 'w', encoding='utf-8', newline='\n').write(g_xml)

conf_p = r'C:\ProgramData\BlueStacks_nxt\bluestacks.conf'
lines = open(r'C:\Users\MAXXXX\.gemini\antigravity\brain\7b6a2408-93d0-41b5-81e5-3d3d7684d93f\scratch\elenx_build\backup\bluestacks.conf', 'r', encoding='utf-8').read().splitlines()
p64_lines = [ln.replace('bst.instance.Pie64.', 'bst.instance.Pie64_1.') for ln in lines if ln.startswith('bst.instance.Pie64.')]
out_lines = []
for ln in lines:
    if ln.startswith('bst.installed_images='):
        ln = 'bst.installed_images="Pie64,Pie64_1"'
    out_lines.append(ln)
for ln in p64_lines:
    if '.adb_port=' in ln: ln = 'bst.instance.Pie64_1.adb_port="5565"'
    elif '.status.adb_port=' in ln: ln = 'bst.instance.Pie64_1.status.adb_port="5565"'
    elif '.first_boot=' in ln: ln = 'bst.instance.Pie64_1.first_boot="1"'
    elif '.display_name=' in ln: ln = 'bst.instance.Pie64_1.display_name="Elenx Test"'
    elif '.max_fps=' in ln: ln = 'bst.instance.Pie64_1.max_fps="400"'
    elif '.enable_high_fps=' in ln: ln = 'bst.instance.Pie64_1.enable_high_fps="1"'
    elif '.enable_vsync=' in ln: ln = 'bst.instance.Pie64_1.enable_vsync="0"'
    elif '.ram=' in ln: ln = 'bst.instance.Pie64_1.ram="3072"'
    elif '.fb_width=' in ln: ln = 'bst.instance.Pie64_1.fb_width="1280"'
    elif '.fb_height=' in ln: ln = 'bst.instance.Pie64_1.fb_height="720"'
    elif '.dpi=' in ln: ln = 'bst.instance.Pie64_1.dpi="240"'
    elif '.google_account_logins=' in ln: ln = 'bst.instance.Pie64_1.google_account_logins=""'
    out_lines.append(ln)
open(conf_p, 'w', encoding='utf-8', newline='\n').write('\n'.join(out_lines) + '\n')
print('Configured Pie64_1 cleanly for optimization verification!')
