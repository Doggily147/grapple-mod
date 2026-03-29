from pythonnet import load
load('coreclr')
import clr
import shutil

clr.AddReference(r"C:\Program Files (x86)\Steam\steamapps\common\Grapple\BepInEx\core\Mono.Cecil.dll")
import Mono.Cecil as Cecil
import Mono.Cecil.Cil as Cil

MANAGED = r"C:\Program Files (x86)\Steam\steamapps\common\Grapple\Grapple_Data\Managed"
GAME_DLL = MANAGED + r"\Assembly-CSharp.dll"
BACKUP = MANAGED + r"\Assembly-CSharp.dll.bak"
MOD_DLL = MANAGED + r"\GrappleArena.dll"
TEMP = r"C:\Users\isaac\GrappleMod\Assembly-CSharp.patched.dll"

print("Restoring from backup...")
shutil.copy2(BACKUP, GAME_DLL)

resolver = Cecil.DefaultAssemblyResolver()
resolver.AddSearchDirectory(MANAGED)
rp = Cecil.ReaderParameters()
rp.AssemblyResolver = resolver
rp.InMemory = True

asm = Cecil.AssemblyDefinition.ReadAssembly(GAME_DLL, rp)
module = asm.MainModule
modAsm = Cecil.AssemblyDefinition.ReadAssembly(MOD_DLL, rp)

# Find ModMenuBoot.Init()
initMethod = None
for t in modAsm.MainModule.Types:
    if t.FullName == "GrappleArena.ModMenuBoot":
        for m in t.Methods:
            if m.Name == "Init": initMethod = m; break

if initMethod is None: print("ERROR: ModMenuBoot.Init() not found"); exit(1)

initRef = module.ImportReference(initMethod)

# Patch GameManager.Awake()
for t in module.Types:
    if t.FullName == "Barji.Managers.Game.GameManager":
        for m in t.Methods:
            if m.Name == "Awake" and m.HasBody:
                il = m.Body.GetILProcessor()
                last = m.Body.Instructions[m.Body.Instructions.Count - 1]
                il.InsertBefore(last, il.Create(Cil.OpCodes.Call, initRef))
                print("Patched GameManager.Awake()")

# Also patch MainMenu.Start() as backup
for t in module.Types:
    if t.FullName == "Barji.UI.MainMenu":
        for m in t.Methods:
            if m.Name == "Start" and m.HasBody:
                il = m.Body.GetILProcessor()
                last = m.Body.Instructions[m.Body.Instructions.Count - 1]
                il.InsertBefore(last, il.Create(Cil.OpCodes.Call, initRef))
                print("Patched MainMenu.Start()")

# Add assembly reference
ref = Cecil.AssemblyNameReference(modAsm.Name.Name, modAsm.Name.Version)
module.AssemblyReferences.Add(ref)

asm.Write(TEMP)
del asm, modAsm
shutil.copy2(TEMP, GAME_DLL)
print("=== SUCCESS ===")
