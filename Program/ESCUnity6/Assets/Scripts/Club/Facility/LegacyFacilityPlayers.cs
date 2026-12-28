using System;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed class LegacyFacilityPlayers : ScriptableObject
    {
        [SerializeField] private GameObject normal, tall, heavy;
        [SerializeField] private Material outfit;
        [SerializeField] private RuntimeAnimatorController controller;

        internal Animator Seat(Transform room, Transform seat, int id, string figure)
        {
            // EMTeamMember.GetBodyType maps the six face shapes to the three rigs in AgentPlayer order.
            string[] parts = (figure ?? string.Empty).Split('_');
            var template = Part("head") switch
            {
                1 or 4 => normal,
                2 or 6 => tall,
                3 or 5 => heavy,
                _ => null
            };
            if (template == null)
                return null;
            var actor = Instantiate(template, room, false);
            actor.name = "Club Player " + id;
            var position = seat.position;
            position.y = 0;
            actor.transform.SetPositionAndRotation(position, seat.rotation);
            foreach (var node in actor.GetComponentsInChildren<Transform>(true))
                node.gameObject.layer = 9;
            foreach (var mesh in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                mesh.sharedMaterial = outfit;

            // AgentPlayerSkin uses child order, including inactive meshes. Zero hides the entire group.
            Select("Hair", Part("hair"));
            Select("Goatee", Part("bread"));
            Select("Glass", Part("glass"));
            var animator = actor.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            animator.Play("PlayComputer", 0, 0);
            return animator;

            int Part(string prefix)
            {
                foreach (string part in parts)
                    if (part.StartsWith(prefix, StringComparison.Ordinal) &&
                        int.TryParse(part.AsSpan(prefix.Length), out int index))
                        return index;
                return 0;
            }

            void Select(string key, int selected)
            {
                int index = 0;
                foreach (Transform child in actor.transform)
                    if (child.name.Contains(key, StringComparison.Ordinal))
                        child.gameObject.SetActive(++index == selected);
            }
        }
    }
}
