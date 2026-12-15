import shutil, subprocess, re

p1 = r'C:\ProgramData\BlueStacks_nxt\Engine\Pie64_1'
shutil.copyfile(p1 + r'\Data_orig.vhdx', p1 + r'\Data.vhdx')
out = subprocess.check_output([r'C:\Program Files\BlueStacks_nxt\BstkVMMgr.exe', 'internalcommands', 'sethduuid', p1 + r'\Data.vhdx'], text=True)
uuid = re.search(r'([0-9a-fA-F-]{36})', out).group(1)

bstk = open(p1 + r'\Pie64_1.bstk', 'r', encoding='utf-8').read()
old = re.search(r'<HardDisk uuid="\{([^}]+)\}" location="Data\.vhdx"', bstk).group(1)
bstk = bstk.replace(old, uuid)
open(p1 + r'\Pie64_1.bstk', 'w', encoding='utf-8', newline='\n').write(bstk)

conf = open(r'C:\ProgramData\BlueStacks_nxt\bluestacks.conf', 'r', encoding='utf-8').read()
conf = re.sub(r'bst\.instance\.Pie64_1\.first_boot="[^"]*"', 'bst.instance.Pie64_1.first_boot="1"', conf)
open(r'C:\ProgramData\BlueStacks_nxt\bluestacks.conf', 'w', encoding='utf-8', newline='\n').write(conf)
print('Cleanly reset Data.vhdx UUID =', uuid)
