using UnityEngine;

namespace ESportsClub.Club
{
    public sealed class LegacyFacilityHint : MonoBehaviour
    {
        [SerializeField] private float rotateSpeed = 10f;
        [SerializeField] private float moveSpeed = 0.5f;
        [SerializeField] private float endMove = 0.5f;
        [SerializeField] private float startMove;

        private Vector3 anchor;
        private float phase;

        private void OnEnable()
        {
            anchor = transform.localPosition;
            phase = 0f;
        }

        private void Update()
        {
            transform.Rotate(0, Time.deltaTime * rotateSpeed, 0);
            phase += Time.deltaTime * moveSpeed;
            float height = Mathf.PingPong(phase, Mathf.Max(0f, endMove - startMove));
            transform.localPosition = new Vector3(anchor.x, startMove + height, anchor.z);
        }
    }
}
