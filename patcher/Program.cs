using Mono.Cecil;
using Mono.Cecil.Cil;

if (args.Length >= 2 && args[0] == "--resolve")
{
    var r = new DefaultAssemblyResolver();
    r.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
    r.AddSearchDirectory("/tmp/pclbin");
    r.AddSearchDirectory("/home/dtguu/.wine-pcl/drive_c/windows/Microsoft.NET/Framework64/v4.0.30319/WPF");
    r.AddSearchDirectory("/home/dtguu/.wine-pcl/drive_c/windows/Microsoft.NET/Framework64/v4.0.30319/Facades");
    r.AddSearchDirectory("/home/dtguu/.wine-pcl/drive_c/windows/Microsoft.NET/Framework64/v4.0.30319");
    var a = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { AssemblyResolver = r });
    int bad = 0, total = 0;
    foreach (var t in a.MainModule.Types.SelectMany(AllTypes))
    foreach (var m in t.Methods)
    {
        if (!m.HasBody) continue;
        foreach (var ins in m.Body.Instructions)
        {
            if (ins.Operand is MemberReference mr)
            {
                total++;
                try { mr.Resolve(); }
                catch (Exception e)
                {
                    bad++;
                    Console.WriteLine($"UNRESOLVED {m.FullName}: {ins} -> {e.Message}");
                }
            }
        }
    }
    Console.WriteLine($"resolved {total - bad}/{total}, failures {bad}");
    return bad == 0 ? 0 : 1;
}

if (args.Length >= 3 && args[0] == "--diff")
{
    var diffResolver = new DefaultAssemblyResolver();
    diffResolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
    diffResolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(args[2]))!);
    var a = AssemblyDefinition.ReadAssembly(args[1], new ReaderParameters { AssemblyResolver = diffResolver });
    var b = AssemblyDefinition.ReadAssembly(args[2], new ReaderParameters { AssemblyResolver = diffResolver });
    string Sig(MethodDefinition m) => m.FullName;
    string Il(MethodDefinition m) => m.HasBody ? string.Join("\n", m.Body.Instructions.Select(i => i.OpCode + " " + i.Operand)) : "<none>";
    var am = a.MainModule.Types.SelectMany(AllTypes).SelectMany(t => t.Methods).ToDictionary(Sig, Il);
    var bm = b.MainModule.Types.SelectMany(AllTypes).SelectMany(t => t.Methods).ToDictionary(Sig, Il);
    foreach (var k in am.Keys.Union(bm.Keys).OrderBy(x => x))
    {
        var av = am.TryGetValue(k, out var x) ? x : "<missing>";
        var bv = bm.TryGetValue(k, out var y) ? y : "<missing>";
        if (av != bv) Console.WriteLine("CHANGED " + k);
    }
    foreach (var fa in a.MainModule.Types.SelectMany(AllTypes).SelectMany(t => t.Fields))
    {
        var fb = b.MainModule.Types.SelectMany(AllTypes).SelectMany(t => t.Fields).FirstOrDefault(f => f.FullName == fa.FullName);
        if (fb != null && !Equals(fa.Constant, fb.Constant)) Console.WriteLine($"CONST {fa.FullName}: {fa.Constant} -> {fb.Constant}");
    }
    return 0;
}

static IEnumerable<TypeDefinition> AllTypes(TypeDefinition t)
{
    yield return t;
    foreach (var n in t.NestedTypes)
        foreach (var x in AllTypes(n)) yield return x;
}

if (args.Length < 3)
{
    Console.Error.WriteLine("usage: PclPatch <target.exe> <reference.exe> <output.exe>");
    return 2;
}
var targetPath = args[0];
var resolver = new DefaultAssemblyResolver();
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(targetPath))!);
var rp = new ReaderParameters { AssemblyResolver = resolver };
var asm = AssemblyDefinition.ReadAssembly(targetPath, rp);
var mod = asm.MainModule;

if (args[1] == "--res")
{
    foreach (var r in mod.Resources)
        Console.WriteLine(r.ResourceType + " " + r.Name + (r is EmbeddedResource er ? " " + er.GetResourceStream().Length : ""));
    return 0;
}
if (args[1] == "--dumpres")
{
    var outDir = args[2];
    Directory.CreateDirectory(outDir);
    foreach (var r in mod.Resources.OfType<EmbeddedResource>())
    {
        if (r.Name.EndsWith(".resources"))
        {
            using var rs = r.GetResourceStream();
            using var rr = new System.Resources.ResourceReader(rs);
            foreach (System.Collections.DictionaryEntry e in rr)
            {
                if (e.Value is byte[] bytes)
                {
                    var fn = Path.Combine(outDir, e.Key + ".dll");
                    File.WriteAllBytes(fn, bytes);
                    Console.WriteLine("extracted " + fn + " " + bytes.Length);
                }
            }
            continue;
        }
        var name = Path.GetFileName(r.Name);
        if (!name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) continue;
        using var fs = File.Create(Path.Combine(outDir, name));
        r.GetResourceStream().CopyTo(fs);
        Console.WriteLine("extracted " + name);
    }
    return 0;
}

var refPath = args[1];
var outPath = args[2];
resolver.AddSearchDirectory(Path.GetDirectoryName(Path.GetFullPath(refPath))!);
var refAsm = AssemblyDefinition.ReadAssembly(refPath, new ReaderParameters { AssemblyResolver = resolver });
var refMod = refAsm.MainModule;

TypeDefinition T(string name) => mod.GetType(name) ?? throw new Exception("type not found: " + name);
MethodDefinition M(TypeDefinition t, string name, int? paramCount = null) =>
    t.Methods.FirstOrDefault(m => m.Name == name && (paramCount == null || m.Parameters.Count == paramCount))
    ?? throw new Exception($"method not found: {t.FullName}::{name}/{paramCount}");

// ---------------------------------------------------------------- 1. PageDownloadInstall.LoaderInit
{
    var t = T("PCL.PageDownloadInstall");
    var m = M(t, "LoaderInit", 0);
    var il = m.Body.GetILProcessor();
    var start = m.Body.Instructions.FirstOrDefault(i => i.OpCode == OpCodes.Ldstr && (string)i.Operand == "关闭下载")
        ?? throw new Exception("LoaderInit: '关闭下载' not found");
    var end = m.Body.Instructions.SkipWhile(i => i != start)
        .FirstOrDefault(i => i.OpCode == OpCodes.Newobj && i.Operand is MethodReference mr && mr.DeclaringType.Name.StartsWith("LoaderTask"))
        ?? throw new Exception("LoaderInit: LoaderTask ctor not found");
    var field = mod.GetType("PCL.ModDownload").Fields.FirstOrDefault(f => f.Name == "DlClientListLoader")
        ?? throw new Exception("DlClientListLoader not found");
    var insertBefore = end.Next!;
    var cur = start;
    while (true)
    {
        var nxt = cur.Next;
        il.Remove(cur);
        if (cur == end) break;
        cur = nxt!;
    }
    il.InsertBefore(insertBefore, il.Create(OpCodes.Ldsfld, field));
    Console.WriteLine("patched: PageDownloadInstall.LoaderInit");
}

// ---------------------------------------------------------------- 2. PageDownloadModify.LoadInstanceFinished
{
    var t = T("PCL.PageDownloadModify");
    var m = M(t, "LoadInstanceFinished", 1);
    var list = m.Body.Instructions;
    bool ok = false;
    for (int i = 0; i + 2 < list.Count; i++)
    {
        if (list[i].OpCode == OpCodes.Callvirt && list[i].Operand is MethodReference mr && mr.Name == "get_CardMinecraft"
            && list[i + 1].OpCode == OpCodes.Ldc_I4_2
            && list[i + 2].OpCode == OpCodes.Callvirt && list[i + 2].Operand is MethodReference sv && sv.Name == "set_Visibility")
        {
            list[i + 1].OpCode = OpCodes.Ldc_I4_0;
            ok = true;
            break;
        }
    }
    if (!ok) throw new Exception("LoadInstanceFinished: CardMinecraft visibility pattern not found");
    Console.WriteLine("patched: PageDownloadModify.LoadInstanceFinished");
}

// ---------------------------------------------------------------- 3. PageDownloadResourceDetail.InitializeStackResourceVersions
{
    var t = T("PCL.PageDownloadResourceDetail");
    var m = M(t, "InitializeStackResourceVersions", 1);
    var body = m.Body;
    var il = body.GetILProcessor();
    var list = body.Instructions;
    int idx = -1;
    for (int i = 4; i < list.Count; i++)
    {
        if (list[i].OpCode == OpCodes.Ldftn && list[i].Operand is MethodReference mr && mr.Name == "Save_Click"
            && list[i - 4].OpCode == OpCodes.Ldarg_1 && list[i + 1].OpCode == OpCodes.Newobj)
        {
            idx = i - 4;
            break;
        }
    }
    if (idx < 0) throw new Exception("InitializeStackResourceVersions: pattern not found");

    // sequence: ldarg.1, callvirt get_Children, ldloc(.s), ldarg.0, ldftn Save_Click, newobj ClickEventHandler,
    //           ldnull, ldloc.1, callvirt ToListItem, callvirt Add, pop
    var children = list[idx + 1].Operand;
    var versionLocal = list[idx + 2].Operand;
    var ctor = list[idx + 5].Operand;
    var toListItem = list[idx + 8].Operand;
    var add = list[idx + 9].Operand;
    var pop = list[idx + 10];

    var install = M(t, "Install_Click", 2);
    var save = (MethodReference)list[idx + 4].Operand;
    var targetField = t.Fields.First(f => f.Name == "TargetResourceType");
    var saveLabel = il.Create(OpCodes.Nop);
    var endLabel = il.Create(OpCodes.Nop);

    var insertBeforeAdd = list[idx + 9]; // Add
    var toRemove = list.Skip(idx + 3).Take(6).ToList();
    foreach (var ins in toRemove) il.Remove(ins);

    var newInstrs = new List<Instruction>
    {
        il.Create(OpCodes.Ldarg_0),
        il.Create(OpCodes.Ldfld, targetField),
        il.Create(OpCodes.Ldc_I4_2),
        il.Create(OpCodes.Bne_Un, saveLabel),
        il.Create(OpCodes.Ldarg_0),
        il.Create(OpCodes.Ldftn, mod.ImportReference(install)),
        il.Create(OpCodes.Newobj, (MethodReference)ctor),
        il.Create(OpCodes.Ldarg_0),
        il.Create(OpCodes.Ldftn, save),
        il.Create(OpCodes.Newobj, (MethodReference)ctor),
        il.Create(OpCodes.Ldloc_1),
        il.Create(OpCodes.Callvirt, (MethodReference)toListItem),
        il.Create(OpCodes.Br, endLabel),
        saveLabel,
        il.Create(OpCodes.Ldarg_0),
        il.Create(OpCodes.Ldftn, save),
        il.Create(OpCodes.Newobj, (MethodReference)ctor),
        il.Create(OpCodes.Ldnull),
        il.Create(OpCodes.Ldloc_1),
        il.Create(OpCodes.Callvirt, (MethodReference)toListItem),
        endLabel
    };
    foreach (var ins in newInstrs) il.InsertBefore(insertBeforeAdd, ins);
    Console.WriteLine("patched: PageDownloadResourceDetail.InitializeStackResourceVersions");
}

// ---------------------------------------------------------------- 4. ModModpack.ModpackInstall() no-arg -> reference body
{
    var t = T("PCL.ModModpack");
    var m = M(t, "ModpackInstall", 0);
    var rt = refMod.GetType("PCL.ModModpack") ?? throw new Exception("ref type missing");
    var rm = rt.Methods.FirstOrDefault(x => x.Name == "ModpackInstall" && x.Parameters.Count == 0)
        ?? throw new Exception("ref method missing");

    var newBody = new MethodBody(m) { InitLocals = rm.Body.InitLocals };
    foreach (var v in rm.Body.Variables)
        newBody.Variables.Add(new VariableDefinition(mod.ImportReference(v.VariableType)));

    var map = new Dictionary<Instruction, Instruction>();
    var tmp = new List<Instruction>();
    foreach (var si in rm.Body.Instructions)
    {
        var ni = Instruction.Create(OpCodes.Nop);
        map[si] = ni;
        tmp.Add(ni);
    }
    for (int k = 0; k < rm.Body.Instructions.Count; k++)
    {
        var si = rm.Body.Instructions[k];
        var ni = tmp[k];
        ni.OpCode = si.OpCode;
        ni.Operand = si.Operand switch
        {
            null => null,
            Instruction target => map[target],
            VariableDefinition v => newBody.Variables[v.Index],
            ParameterDefinition p => newBody.Method.Parameters[p.Index],
            MethodReference mr => mod.ImportReference(mr),
            FieldReference fr => mod.ImportReference(fr),
            TypeReference tr => mod.ImportReference(tr),
            _ => si.Operand
        };
    }
    foreach (var ni in tmp) newBody.Instructions.Add(ni);
    m.Body = newBody;
    Console.WriteLine("patched: ModModpack.ModpackInstall() restored from reference");
}

// ---------------------------------------------------------------- 5. ModModpack.ModpackInstall(String,String,String): remove throw
{
    var t = T("PCL.ModModpack");
    var m = t.Methods.First(x => x.Name == "ModpackInstall" && x.Parameters.Count == 3);
    var body = m.Body;
    var list = body.Instructions;
    var start = list.FirstOrDefault(i => i.OpCode == OpCodes.Ldstr && ((string)i.Operand).StartsWith("为遵守相关法律法规"))
        ?? throw new Exception("ModpackInstall(3): throw string not found");
    if (start.Next?.OpCode != OpCodes.Newobj || start.Next.Next?.OpCode != OpCodes.Throw)
        throw new Exception("ModpackInstall(3): unexpected pattern");
    var after = start.Next.Next.Next!;
    foreach (var ins in list)
        if (ins.Operand == start || ins.Operand == start.Next || ins.Operand == start.Next.Next)
            ins.Operand = after;
    foreach (var h in body.ExceptionHandlers)
    {
        if (h.TryStart == start || h.TryStart == start.Next || h.TryStart == start.Next.Next) h.TryStart = after;
        if (h.TryEnd == start || h.TryEnd == start.Next || h.TryEnd == start.Next.Next) h.TryEnd = after;
        if (h.HandlerStart == start || h.HandlerStart == start.Next || h.HandlerStart == start.Next.Next) h.HandlerStart = after;
        if (h.HandlerEnd == start || h.HandlerEnd == start.Next || h.HandlerEnd == start.Next.Next) h.HandlerEnd = after;
    }
    var t1 = start.Next!;
    var t2 = t1.Next!;
    body.GetILProcessor().Remove(start);
    body.GetILProcessor().Remove(t1);
    body.GetILProcessor().Remove(t2);
    Console.WriteLine("patched: ModModpack.ModpackInstall(3) throw removed");
}

// ---------------------------------------------------------------- 6. update log wording (cosmetic)
{
    var t = T("PCL.FormMain");
    var m = t.Methods.FirstOrDefault(x => x.Name == "ShowUpdateLog");
    if (m != null)
    {
        foreach (var i in m.Body.Instructions)
            if (i.OpCode == OpCodes.Ldstr && ((string)i.Operand).StartsWith("删除：为遵守相关法律法规"))
                i.Operand = "新增：已恢复 MC 下载功能（本构建）";
        Console.WriteLine("patched: ShowUpdateLog wording");
    }
}

// ---------------------------------------------------------------- 7. literal flag consistency
{
    var t = T("PCL.ModSecret");
    var f = t.Fields.FirstOrDefault(x => x.Name == "RestrictMcDownload");
    if (f != null) f.Constant = false;
}

asm.Write(outPath);
Console.WriteLine("written: " + outPath);
return 0;
