using System;
using System.IO;
using System.Linq;
using System.Text;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class PrepareOriginalPlayer
{
    public static void Main(string[] args)
    {
        var data = Path.Combine(args[0], "ESports Club_Data");
        var managed = Path.Combine(data, "Managed");
        var assembly = Path.Combine(managed, "Assembly-CSharp.dll");
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managed);

        using (var game = ModuleDefinition.ReadModule(assembly, new ReaderParameters { AssemblyResolver = resolver }))
        using (var harness = ModuleDefinition.ReadModule(Path.Combine(managed, "OriginalBo1Probe.dll")))
        {
            var run = game.ImportReference(harness.GetType("OriginalBo1Probe").Methods.Single(method => method.Name == "Run"));
            foreach (string platformName in new[] { "SteamManager", "WeGameManager" })
            {
                var platform = game.GetType(platformName);
                foreach (var method in platform.Methods.Where(method =>
                    method.Name == "Awake" || method.Name == "Start" || method.Name == "Update" ||
                    method.Name == "OnEnable" || method.Name == "OnDestroy"))
                {
                    Replace(method);
                }
            }

            // Keep the original singleton lifecycle, then boot directly into the test.
            var startup = game.GetType("GameManager");
            KeepBaseAwake(startup.Methods.Single(method => method.Name == "Awake"));
            Replace(startup.Methods.Single(method => method.Name == "Update"));
            Replace(startup.Methods.Single(method => method.Name == "Start"), run);

            // The probe drives the original match itself and renders with the null device.
            var moba = game.GetType("MobaGame");
            foreach (var method in moba.Methods.Where(method =>
                method.Name == "Start" || method.Name == "OnDisable" || method.Name == "ShowBlurEffect"))
            {
                Replace(method);
            }

            game.Write(assembly + ".probe");
        }

        File.Replace(assembly + ".probe", assembly, null);
        SetTestIdentity(Path.Combine(data, "app.info"), 1);
        SetTestIdentity(Path.Combine(data, "globalgamemanagers"), 2);
    }

    private static void KeepBaseAwake(MethodDefinition method)
    {
        var baseAwake = (MethodReference)method.Body.Instructions.Single(instruction =>
            instruction.OpCode == OpCodes.Call && ((MethodReference)instruction.Operand).Name == "Awake").Operand;

        Replace(method);
        var il = method.Body.GetILProcessor();
        var returnInstruction = method.Body.Instructions.Last();
        il.InsertBefore(returnInstruction, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(returnInstruction, il.Create(OpCodes.Call, baseAwake));
    }

    private static void Replace(MethodDefinition method, MethodReference call = null)
    {
        if (method.ReturnType.MetadataType != MetadataType.Void)
            throw new InvalidOperationException("Unexpected startup signature: " + method.FullName);

        method.Body = new MethodBody(method);
        var il = method.Body.GetILProcessor();
        if (call != null)
            il.Append(il.Create(OpCodes.Call, call));

        il.Append(il.Create(OpCodes.Ret));
    }

    private static void SetTestIdentity(string path, int productOccurrences)
    {
        byte[] data = File.ReadAllBytes(path);
        ReplaceIdentity(data, "CraftsmanGames", "Es2027TestLabX", 1);
        ReplaceIdentity(data, "ESports Club", "Es2027 BO1 X", productOccurrences);
        File.WriteAllBytes(path, data);
    }

    private static void ReplaceIdentity(byte[] data, string oldText, string newText, int expected)
    {
        byte[] oldBytes = Encoding.ASCII.GetBytes(oldText);
        byte[] newBytes = Encoding.ASCII.GetBytes(newText);
        if (oldBytes.Length != newBytes.Length)
            throw new InvalidOperationException("Serialized Unity identity lengths differ.");

        int occurrences = 0;
        for (int offset = 0; offset <= data.Length - oldBytes.Length; offset++)
        {
            int index = 0;
            while (index < oldBytes.Length && data[offset + index] == oldBytes[index])
                index++;

            if (index != oldBytes.Length)
                continue;

            Buffer.BlockCopy(newBytes, 0, data, offset, newBytes.Length);
            occurrences++;
        }

        if (occurrences != expected)
            throw new InvalidOperationException("Unexpected Unity player identity layout: " + oldText);
    }
}
