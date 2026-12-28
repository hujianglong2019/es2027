using System;
using System.Collections;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningFacilityEffectsValidation
    {
        [MenuItem("Tools/ESports Club/Validate Recovery and Dining Room Effects")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateRecoveryAndDiningRoom();
        [MenuItem("Tools/ESports Club/Validate Facility Model Assets")]
        public static void RunScenes() => LegacyOpeningRegularSeasonValidation.ValidateFacilityModelAssets();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateFacilityUpgradeInHome()
        {
            var preview = UnityEngine.Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var league = CreateLeague();
            var field = typeof(LegacyOpeningPreview).GetField("league", Internal);
            field.SetValue(preview, league);
            var ambientMode = RenderSettings.ambientMode;
            var ambientSky = RenderSettings.ambientSkyColor;
            InvokeRegionalCup(preview, "OpenHome", league.OpeningDate);
            var before = (LegacyOpeningFacility)ReadRegionalCup(preview, "facility");
            yield return null;
            Require(before != null && HasRoom(before, "TrainingRoom1"), "The opening home should mount its original training room.");
            CheckPlayers(before, league);
            DateTime day = new DateTime(2017, 3, 15);
            BuildTreatmentFacility(league, day);
            var upgraded = (LegacyOpeningFacility)ReadRegionalCup(preview, "facility");
            yield return null;
            Require(upgraded != null && upgraded != before && upgraded.name.StartsWith("BuildLevel3", StringComparison.Ordinal) &&
                HasRoom(upgraded, "TrainingRoom1") && HasRoom(upgraded, "HealthCenterRoom1") && HasRoom(upgraded, "DiningRoom1"),
                "Construction completion should switch the actual home and mount the level-three room models.");
            CheckPlayers(upgraded, league);
            var construction = ReadRegionalCup(league, "Construction");
            Require((bool)InvokeRegionalCup(construction, "TryOrder", "TrainingRoom", day), "The room must support an actual level-two upgrade.");
            var active = ReadRegionalCup(construction, "Active");
            day = (DateTime)ReadRegionalCup(active, "CompletionDay");
            InvokeRegionalCup(construction, "AdvanceThrough", day);
            yield return null;
            Require(HasRoom(upgraded, "TrainingRoom2") && !HasRoom(upgraded, "TrainingRoom1"),
                "An upgraded room must replace its old live variant in the same building.");

            CheckPlayers(upgraded, league);
            var (restored, _) = Reload(league, day);
            InvokeRegionalCup(preview, "ReleaseHome");
            Require(RenderSettings.ambientMode == ambientMode && RenderSettings.ambientSkyColor == ambientSky,
                "Leaving a manager save must restore the previous scene lighting.");
            field.SetValue(preview, restored);
            InvokeRegionalCup(preview, "OpenHome", day);
            yield return null;
            var reopened = (LegacyOpeningFacility)ReadRegionalCup(preview, "facility");
            var camera = (Camera)ReadRegionalCup(preview, "facilityCamera");
            Require(reopened != upgraded && HasRoom(reopened, "TrainingRoom2") && HasRoom(reopened, "HealthCenterRoom1") &&
                Mathf.Approximately(camera.orthographicSize, 13f) && camera.cullingMask == 1536,
                "The saved facility rooms and original level-three camera must reopen.");
            CheckPlayers(reopened, restored);
            Debug.Log("Facility home upgrade Play Mode passed: native construction, base and room swaps, camera and replayed save.");

            static void CheckPlayers(LegacyOpeningFacility facility, LegacyOpeningLeague state)
            {
                var team = ((IEnumerable)ReadRegionalCup(state, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
                var computers = facility.GetComponentsInChildren<LegacyFacilityItem>()
                    .Where(item => item.Type == LegacyFacilityItem.ItemType.Computer).ToArray();
                var players = facility.GetComponentsInChildren<Animator>()
                    .Where(item => item.name.StartsWith("Club Player ", StringComparison.Ordinal)).ToArray();
                Require(players.Length == team.Length && players.Length >= 5 && computers.Length > 0,
                    $"The training room should seat the actual roster. Actors {players.Length}, members {team.Length}, PCs {computers.Length}.");
                for (int i = 0; i < players.Length; i++)
                {
                    var player = players[i];
                    var seat = computers[Math.Min(i, computers.Length - 1)].transform;
                    var position = seat.position;
                    position.y = 0;
                    Require(player.name == "Club Player " + team[i].Id && player.transform.position == position &&
                        Quaternion.Angle(seat.rotation, player.transform.rotation) < 0.1f, "Seat order and orientation must follow the roster.");
                    Require(player.avatar != null && player.avatar.isHuman && player.avatar.isValid &&
                        player.runtimeAnimatorController.animationClips.Any(clip => clip.name == "playgame" && clip.isLooping),
                        "The original seated animation and humanoid rig must survive importing and reloading.");
                    var meshes = player.GetComponentsInChildren<SkinnedMeshRenderer>();
                    Require(meshes.Length > 0 && meshes.All(m => m.gameObject.layer == 9 && m.sharedMesh != null &&
                        m.sharedMaterial != null && m.sharedMaterial.mainTexture != null), "Visible body parts need the original material and layer.");
                }
            }

            static bool HasRoom(LegacyOpeningFacility facility, string name) =>
                facility.GetComponentsInChildren<Transform>(false).Any(item => item.name == name);
        }

        internal static void ValidateFacilityModelAssets()
        {
            string[] names = { "TrainingRoom", "BedRoom", "EntertainmentRoom", "DiningRoom", "PeripheralProductsRoom",
                "GYMRoom", "HealthCenterRoom", "MediaRoom" };
            int count = 0;
            for (int level = 1; level <= 3; level++)
            {
                string basePath = level == 1 ? "Assets/Content/Facility/BuildLevel1.prefab" :
                    $"Assets/Resources/Build/Facility/Levels/BuildLevel{level}.prefab";
                var facility = AssetDatabase.LoadAssetAtPath<GameObject>(basePath);
                Require(facility != null && facility.GetComponent<LegacyOpeningFacility>() != null,
                    $"The original level {level} should load as the manager facility.");
                ValidateRenderers(facility, basePath);
                foreach (string name in names.Take(level == 1 ? 3 : level == 2 ? 5 : 8))
                    for (int roomLevel = 1; roomLevel <= 5; roomLevel++)
                    {
                        string path = $"Build/Facility/SceneUnit/{name}/Level{level}/{name}{roomLevel}";
                        var room = Resources.Load<GameObject>(path);
                        Require(room != null && room.GetComponentsInChildren<MeshRenderer>(true).Length > 0,
                            $"The original authored room should load at {path}.");
                        ValidateRenderers(room, path);
                        count++;
                    }
            }
            Debug.Log($"Original facility model assets validated: three bases and {count} room variants.");

            static void ValidateRenderers(GameObject asset, string path)
            {
                Require(asset.GetComponentsInChildren<Transform>(true).All(node => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0),
                    $"No original component should reference a missing script under {path}.");
                foreach (var mesh in asset.GetComponentsInChildren<MeshFilter>(true))
                    Require(mesh.sharedMesh != null, $"Missing {mesh.name} mesh under {path}.");
                foreach (var renderer in asset.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    Require(renderer.sharedMesh != null && renderer.rootBone != null, $"Missing {renderer.name} rig under {path}.");
                foreach (var renderer in asset.GetComponentsInChildren<Renderer>(true).Where(item => item is not ParticleSystemRenderer))
                    Require(renderer.sharedMaterials.All(material => material != null && material.shader != null && material.shader.isSupported),
                        $"Missing or unsupported {renderer.name} material under {path}: " +
                        string.Join(", ", renderer.sharedMaterials.Select(material => material == null ? "<null>" : material.shader?.name)));
                foreach (var sprite in asset.GetComponentsInChildren<SpriteRenderer>(true))
                    if (sprite.GetComponent<LegacyTrainingComputerScreen>() != null)
                        Require(sprite.sprite != null, $"The training monitor must retain its original first sprite under {path}.");
            }
        }

        internal static void ValidateRecoveryAndDiningRoom()
        {
            var league = CreateLeague();
            DateTime built = new DateTime(2017, 3, 15);
            BuildTreatmentFacility(league, built);
            var construction = ReadRegionalCup(league, "Construction");
            var (bedChance, _) = ((float, float))InvokeRegionalCup(construction, "RoomBonusOn", "BedRoom", built);
            var (healthChance, _) = ((float, float))InvokeRegionalCup(construction, "RoomBonusOn", "HealthCenter", built);
            Require(bedChance == .08f && healthChance == .1f, "Constructed rooms must expose their original dated level effects.");

            var viewHost = new GameObject("Facility Effects View Probe", typeof(RectTransform));
            try
            {
                var viewType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFacilityView", true);
                var view = Activator.CreateInstance(viewType, Internal, null, new object[]
                {
                    viewHost.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"),
                    (Action)(() => { }), (Action<string>)(_ => { }), (Action)(() => { })
                }, null);
                InvokeRegionalCup(view, "Show", league, built);
                var display = viewHost.GetComponentsInChildren<UnityEngine.UI.Text>().Select(label => label.text).ToArray();
                Require(display.Any(text => text.Contains("8% 概率积累")) &&
                    display.Any(text => text.Contains("10% 概率多恢复")) &&
                    display.Any(text => text.Contains("概率增加") && text.Contains("点士气")) &&
                    display.Any(text => text.Contains("允许") && text.Contains("项代言")) &&
                    display.Any(text => text.Contains("调解保护")),
                    "The facility management panel must show the applied recovery, dining, endorsement and entertainment effects.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewHost);
            }

            var training = ReadRegionalCup(league, "Training");
            var roll = training.GetType().GetMethod("FacilityRoll", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            int seed = (int)DialogueField(training, "gameSeed");
            var member = RetirementLineup(league)[0];
            float Roll(int salt, DateTime day) => (float)roll.Invoke(null, new object[] { seed, member.Id, salt, day, day });
            DateTime[] dates = Enumerable.Range(0, 200).Select(offset => built.AddDays(offset)).ToArray();
            var bedDays = dates.Where(day => Roll(-1, day) <= bedChance && Roll(-2, day) > healthChance).Take(2).ToArray();
            DateTime healthDay = dates.First(day => day > bedDays[^1] && Roll(-2, day) <= healthChance && Roll(-1, day) > bedChance);
            InvokeRegionalCup(league, "ReplaceTrainingMember", member, member.Experience, member.Draft.Abilities, 0);
            member = RetirementLineup(league)[0];
            Require((int)InvokeRegionalCup(training, "RecoverEndurance", member, bedDays[0]) == 1,
                "The first original bed bonus stores one point and applies only baseline recovery.");
            (league, _) = Reload(league, bedDays[0]);
            training = ReadRegionalCup(league, "Training");
            member = RetirementLineup(league)[0];
            Require(member.Draft.Endurance == 0 &&
                (int)InvokeRegionalCup(training, "RecoverEndurance", member, bedDays[^1]) == 2 &&
                (int)InvokeRegionalCup(training, "RecoverEndurance", member, healthDay) == 2,
                "The second bed bonus uses the persisted credit and the health room adds one point at low endurance.");

            var fixture = league.GetNextPlayerFixture(built, _ => false);
            Require(fixture != null, "The test requires a real upcoming fixture with a dining room.");
            var relations = ReadRegionalCup(league, "TeamRelations");
            var lineup = RetirementLineup(league);
            var ratings = lineup.Select((starter, index) => (starter.Id, Rating: (float)(5 - index))).ToArray();
            float[] baseline = lineup.Select(starter => (float)InvokeRegionalCup(relations, "GetMoraleAdjustment", starter.Id)).ToArray();
            InvokeRegionalCup(relations, "RecordMatchMorale", fixture, true, ratings);
            float[] gains = lineup.Select((starter, index) =>
                (float)InvokeRegionalCup(relations, "GetMoraleAdjustment", starter.Id) - baseline[index]).ToArray();
            Require(gains.All(gain => gain is >= 1f and <= 2.5f),
                "The winning lineup must gain original base morale plus the dining-room roll.");
            InvokeRegionalCup(relations, "RecordMatchMorale", fixture, false, ratings);
            float[] effects = lineup.Select((starter, index) =>
                (float)InvokeRegionalCup(relations, "GetMoraleAdjustment", starter.Id) - baseline[index]).ToArray();
            Require(effects.Zip(gains, (next, previous) => Math.Abs(next - previous)).Take(2).All(delta => delta < .0001f) &&
                effects.Zip(gains, (next, previous) => next - previous).Skip(2).All(delta => Math.Abs(delta + 1f) < .0001f),
                "Only the three lowest distinct ratings lose morale on defeat.");
            Debug.Log("Recovery and dining effects validated: original level chances, accumulated bed bonus, low endurance recovery and result morale.");
        }
    }
}
