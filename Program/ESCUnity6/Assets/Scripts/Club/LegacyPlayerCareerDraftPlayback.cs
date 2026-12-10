using System;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerDraftPlayback : MonoBehaviour
    {
        private Action next;
        private float time;

        internal void Schedule(Action turn)
        {
            next = turn;
            time = Time.unscaledTime + .12f;
        }

        private void Update()
        {
            if (next == null || Time.unscaledTime < time)
                return;
            var turn = next;
            next = null;
            turn();
        }

        private void OnDisable() => next = null;
    }
}