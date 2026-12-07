using UnityEngine;

namespace ESportsClub.Club
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class LegacyTrainingComputerScreen : MonoBehaviour
    {
        [SerializeField] private Texture2D[] sprite;
        [SerializeField] private float changeSpeed = 2f;

        private SpriteRenderer screen;
        private Sprite[] frames;
        private float elapsed;

        private void Awake()
        {
            screen = GetComponent<SpriteRenderer>();
            var original = screen.sprite;
            frames = new Sprite[sprite.Length];
            for (int i = 0; i < frames.Length; i++)
                frames[i] = Sprite.Create(sprite[i], original.rect, new Vector2(0.5f, 0.5f), original.pixelsPerUnit);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed < changeSpeed)
                return;

            screen.sprite = frames[Random.Range(0, frames.Length)];
            elapsed = 0f;
        }

        private void OnDestroy()
        {
            foreach (var frame in frames)
                Destroy(frame);
        }
    }
}
