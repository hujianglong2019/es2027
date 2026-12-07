using UnityEngine;

namespace ESportsClub.Club
{
    public sealed class LegacyFacilityItem : MonoBehaviour
    {
        public enum ItemType { Computer, Bed, RunningMachine, Reading, Billiards, ConsoleGame }

        [SerializeField] private ItemType _type;

        public ItemType Type => _type;
    }
}
