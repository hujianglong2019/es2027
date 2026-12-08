using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

internal static class RelinkMatch
{
    private static string Name(string name) => name switch
    {
        "Assembly-CSharp" => "ESportsClub.Legacy.Game",
        "Assembly-CSharp-firstpass" => "ESportsClub.Legacy.FirstPass",
        _ => name
    };

    public static void Main(string[] args)
    {
        var resolver = new DefaultAssemblyResolver();
        resolver.AddSearchDirectory(args[0]);
        using var native = AssemblyDefinition.ReadAssembly(args[2]);
        foreach (string module in new[] { "Assembly-CSharp-firstpass", "Assembly-CSharp" })
        {
            using var assembly = AssemblyDefinition.ReadAssembly(Path.Combine(args[0], module + ".dll"),
                new ReaderParameters { AssemblyResolver = resolver });
            assembly.Name.Name = Name(assembly.Name.Name);
            var game = assembly.MainModule;
            foreach (AssemblyNameReference reference in game.AssemblyReferences)
                reference.Name = Name(reference.Name);
            if (module == "Assembly-CSharp")
            {
                var map = game.GetType("MobaCoreMap");
                var mapSlot = new FieldDefinition("Unity6ProbeMap", FieldAttributes.Public | FieldAttributes.Static, map);
                map.Fields.Add(mapSlot);
                var loader = map.Methods.Single(method => method.Name == "LoadMapData");
                loader.Body = new MethodBody(loader);
                var il = loader.Body.GetILProcessor();
                il.Append(il.Create(OpCodes.Ldsfld, mapSlot));
                il.Append(il.Create(OpCodes.Ret));

                var core = game.GetType("MobaCoreGame");
                var initialize = core.Methods.Single(method => method.Name == "Init");
                var oldRandom = initialize.Body.Instructions.Single(inst => inst.OpCode == OpCodes.Newobj &&
                    ((MethodReference)inst.Operand).DeclaringType.FullName == "System.Random");
                var randomType = native.MainModule.GetType("ESportsClub.Simulation.LegacyMobaRandom");
                oldRandom.Operand = game.ImportReference(randomType.Methods.Single(m => m.IsConstructor && m.Parameters.Count == 1));

                var text = game.GetType("XL.Game.Language.Language").Methods.Single(method => method.Name == "GetText");
                text.Body = new MethodBody(text);
                il = text.Body.GetILProcessor();
                il.Append(il.Create(OpCodes.Ldarg_1));
                il.Append(il.Create(OpCodes.Ret));

                Mute(game, "UIMobaSimBattle", "Awake", "Update", "ClearLogger", "UpdateLogger", "ShowVSTitle");
                Mute(game, "UIMobaSimBattleItem", "Update", "Show", "ShowHP", "ShowBuff", "ShowResult", "PlayEffect");
                Mute(game, "UIMobaSimBattleHero", "Show");
                Mute(game, "UIMobaSimBattleOptionDetail", "Show");
                Mute(game, "UIMobaSimBattleOptionViewer", "Show", "Refresh", "Update", "EndBattle");
                Mute(game, "UIMobaSimBattleOptionItem", "Awake");
                Mute(game, "MobaGame", "ShowBlurEffect");
                Mute(game, "MobaUIController", "Awake", "Start", "Update", "OnEnable", "OnDisable");
                Mute(game, "AudioManager", "PlayerMusicBg", "PlayAudioEffect");

                var choice = game.GetType("MobaEvent").Methods.Single(method => method.Name == "SetTeamChoosed");
                var choiceIl = choice.Body.GetILProcessor();
                var localWrite = choice.Body.Instructions.First(inst => inst.OpCode == OpCodes.Stelem_I4);
                while (localWrite.Next != null)
                    choiceIl.Remove(localWrite.Next);
                choiceIl.Append(choiceIl.Create(OpCodes.Ret));

                var battle = game.GetType("UIMobaSimBattle");
                var displayedItem = new FieldDefinition("Unity6ProbeItem", FieldAttributes.Public, game.GetType("UIMobaSimBattleItem"));
                battle.Fields.Add(displayedItem);
                var lookup = battle.Methods.Single(method => method.Name == "GetBattleItem");
                lookup.Body = new MethodBody(lookup);
                il = lookup.Body.GetILProcessor();
                il.Append(il.Create(OpCodes.Ldarg_0));
                il.Append(il.Create(OpCodes.Ldfld, displayedItem));
                il.Append(il.Create(OpCodes.Ret));


                var legacySort = native.MainModule.GetType("ESportsClub.Simulation.LegacyMobaOrdering")
                    .Methods.Single(method => method.Name == "Sort");
                int sorts = 0;
                foreach (var type in game.Types.SelectMany(WithNested))
                foreach (var host in type.Methods.Where(method => method.HasBody))
                foreach (var inst in host.Body.Instructions)
                {
                    if (inst.OpCode != OpCodes.Callvirt && inst.OpCode != OpCodes.Call)
                        continue;
                    if (inst.Operand is not MethodReference reference || reference.Name != "Sort"
                        || reference.DeclaringType is not GenericInstanceType list
                        || list.ElementType.FullName != "System.Collections.Generic.List`1"
                        || reference.Parameters.Count != 1
                        || reference.Parameters[0].ParameterType.GetElementType().FullName != "System.Comparison`1")
                        continue;
                    var replacement = new GenericInstanceMethod(game.ImportReference(legacySort));
                    replacement.GenericArguments.Add(list.GenericArguments[0]);
                    inst.OpCode = OpCodes.Call;
                    inst.Operand = replacement;
                    sorts++;
                }
                Console.WriteLine("Relinked list comparison sort callers: " + sorts);

            }
            assembly.Write(Path.Combine(args[1], assembly.Name.Name + ".dll"));
            Console.WriteLine(assembly.Name.Name);
        }
    }

    private static void Mute(ModuleDefinition game, string type, params string[] methods)
    {
        foreach (var method in game.GetType(type).Methods.Where(item => methods.Contains(item.Name) && item.ReturnType.MetadataType == MetadataType.Void))
        {
            method.Body = new MethodBody(method);
            method.Body.GetILProcessor().Append(Instruction.Create(OpCodes.Ret));
        }
    }


    private static System.Collections.Generic.IEnumerable<TypeDefinition> WithNested(TypeDefinition type)
    {
        yield return type;
        foreach (var nested in type.NestedTypes)
            foreach (var descendant in WithNested(nested))
                yield return descendant;
    }

}
