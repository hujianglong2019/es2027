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
        bool fps = args.Length == 2 && args[1] == "fps";
        string probe = fps ? "OriginalFpsProbe" : "OriginalBo1Probe";
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(managed);

        using (var game = ModuleDefinition.ReadModule(assembly, new ReaderParameters { AssemblyResolver = resolver }))
        using (var harness = ModuleDefinition.ReadModule(Path.Combine(managed, probe + ".dll")))
        {
            var run = game.ImportReference(harness.GetType(probe).Methods.Single(method => method.Name == "Run"));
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
            var spectator = game.GetType(fps ? "CSGameManager" : "MobaGame");
            foreach (var method in spectator.Methods.Where(method => method.Name == "Start" ||
                method.Name == "ShowBlurEffect" || (!fps && method.Name == "OnDisable")))
            {
                Replace(method);
            }

            // Only the disposable FPS test copy receives these observational callbacks.
            // Keep every original instruction and random call, including early returns.
            if (fps)
            {
                var player = game.GetType("CSPlayer");
                var source = harness.GetType(probe);
                var signal = player.Methods.Single(method => method.Name == "StimulatePlayer" &&
                    method.Parameters.Count == 4 && method.Parameters[0].ParameterType.Name == "CSPlayerStimulation" &&
                    method.Parameters[1].ParameterType.FullName == "UnityEngine.Vector2" &&
                    method.Parameters[2].ParameterType.MetadataType == MetadataType.Single);
                ObserveHoldComparison(game.GetType("BehaviorDesigner.Runtime.Tasks.Hold").Methods.Single(method =>
                    method.Name == "OnUpdate" && !method.HasParameters),
                    game.ImportReference(source.Methods.Single(method => method.Name == "ObserveHoldComparison")));
                ObserveEntry(signal, game.ImportReference(source.Methods.Single(method => method.Name == "ObserveSignal")));
                ObserveEntry(player.Methods.Single(method => method.Name == "ChooseHotPoint" && !method.HasParameters),
                    game.ImportReference(source.Methods.Single(method => method.Name == "ObserveHold")));
            }
            game.Write(assembly + ".probe");
        }

        File.Replace(assembly + ".probe", assembly, null);
        string product = fps ? "Es2027 FPS X" : "Es2027 BO1 X";
        SetTestIdentity(Path.Combine(data, "app.info"), product, 1);
        SetTestIdentity(Path.Combine(data, "globalgamemanagers"), product, 2);
    }

    // Observe the operands already read from the behaviour tree and the actual
    // branch result. Never evaluate a SharedVariable getter or equality twice.
    private static void ObserveHoldComparison(MethodDefinition target, MethodReference observer)
    {
        var code = target.Body.Instructions;
        var comparison = code.Single(instruction => instruction.OpCode == OpCodes.Call &&
            ((MethodReference)instruction.Operand).FullName ==
                "System.Boolean UnityEngine.Vector2::op_Equality(UnityEngine.Vector2,UnityEngine.Vector2)");
        var branch = comparison.Next;
        var player = (FieldReference)code.Single(instruction => instruction.OpCode == OpCodes.Ldfld &&
            ((FieldReference)instruction.Operand).FullName == "CSPlayer BehaviorDesigner.Runtime.Tasks.BaseAction::_player").Operand;
        if (branch.OpCode != OpCodes.Brfalse && branch.OpCode != OpCodes.Brfalse_S)
            throw new InvalidOperationException("Unexpected Hold comparison branch.");
        var vector = ((MethodReference)comparison.Operand).Parameters[0].ParameterType;
        var position = new VariableDefinition(vector);
        var destination = new VariableDefinition(vector);
        target.Body.Variables.Add(position);
        target.Body.Variables.Add(destination);
        var il = target.Body.GetILProcessor();
        il.InsertBefore(comparison, il.Create(OpCodes.Stloc, destination));
        il.InsertBefore(comparison, il.Create(OpCodes.Stloc, position));
        il.InsertBefore(comparison, il.Create(OpCodes.Ldloc, position));
        il.InsertBefore(comparison, il.Create(OpCodes.Ldloc, destination));
        il.InsertBefore(branch, il.Create(OpCodes.Dup));
        il.InsertBefore(branch, il.Create(OpCodes.Ldarg_0));
        il.InsertBefore(branch, il.Create(OpCodes.Ldfld, player));
        il.InsertBefore(branch, il.Create(OpCodes.Ldloc, position));
        il.InsertBefore(branch, il.Create(OpCodes.Ldloc, destination));
        il.InsertBefore(branch, il.Create(OpCodes.Call, observer));
    }

    private static void ObserveEntry(MethodDefinition target, MethodReference observer)
    {
        var il = target.Body.GetILProcessor();
        var first = target.Body.Instructions.First();
        var arguments = new[] { OpCodes.Ldarg_0, OpCodes.Ldarg_1, OpCodes.Ldarg_2, OpCodes.Ldarg_3 };
        for (int i = 0; i < observer.Parameters.Count; i++)
            il.InsertBefore(first, il.Create(arguments[i]));
        il.InsertBefore(first, il.Create(OpCodes.Call, observer));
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

    private static void SetTestIdentity(string path, string product, int productOccurrences)
    {
        byte[] data = File.ReadAllBytes(path);
        ReplaceIdentity(data, "CraftsmanGames", "Es2027TestLabX", 1);
        ReplaceIdentity(data, "ESports Club", product, productOccurrences);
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
