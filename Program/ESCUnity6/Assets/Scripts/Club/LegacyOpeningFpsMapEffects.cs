using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsMapEffects
    {
        private const string Assets = "UI/Club/FpsEffects/";
        private const int ParticleLayer = 30;
        private const float ShotDuration = .05f, ExplosionDuration = 4f;
        private static readonly Color DefenseShot = new(0f, .04827571f, 1f, 1f);
        private readonly RectTransform map;
        private readonly int width, height;
        private readonly Image[,] shots = new Image[2, 5];
        private readonly float[,] shotTimes = new float[2, 5];
        private readonly RectTransform effects;
        private readonly Sprite trajectory;
        private GameObject particleStage, explosion;
        private RawImage explosionImage;
        private ParticleSystem particles;
        private Camera camera;
        private RenderTexture shadow, lit;
        private Material composite;
        private float explosionTime;

        internal LegacyOpeningFpsMapEffects(RectTransform map, LegacyFpsBattlefield battlefield)
        {
            this.map = map;
            width = battlefield.Width;
            height = battlefield.Height;
            effects = new GameObject("FPS Map Effects", typeof(RectTransform)).GetComponent<RectTransform>();
            effects.gameObject.layer = map.gameObject.layer;
            effects.SetParent(map, false);
            effects.SetAsFirstSibling();
            trajectory = Resources.Load<Sprite>(Assets + "trajectory");
        }

        internal bool HoldingRound => explosionTime > ExplosionDuration - 1f;

        internal void Play(LegacyFpsMatchFrame frame)
        {
            foreach (var entry in frame.Events)
            {
                if (entry.Kind == LegacyFpsMatchEventKind.Shot)
                    ShowShot(entry, (entry.Side == 0) == frame.FirstOnDefense);
                else if (entry.Kind == LegacyFpsMatchEventKind.BombExploded)
                    ShowExplosion(entry);
            }
        }

        private Vector2 Position(Vector2 grid) =>
            new((grid.x / width - .5f) * map.rect.width, (grid.y / height - .5f) * map.rect.height);

        private T Graphic<T>(string name) where T : Graphic
        {
            var graphic = new GameObject(name, typeof(RectTransform), typeof(T)).GetComponent<T>();
            graphic.gameObject.layer = effects.gameObject.layer;
            graphic.rectTransform.SetParent(effects, false);
            graphic.raycastTarget = false;
            return graphic;
        }

        private void ShowShot(LegacyFpsMatchEvent shot, bool defense)
        {
            if (trajectory == null)
                return;
            var source = new Vector2(shot.X, shot.Y);
            var target = new Vector2(shot.TargetX, shot.TargetY);
            Vector2 direction = (Position(target) - Position(source)).normalized;
            if (direction == Vector2.zero)
                return;
            if (!shot.HitTarget)
                target += new Vector2(.7f, .7f);
            float worldScale = map.rect.width / 40f;
            float projectedDistance = Vector2.Distance(source, target) * worldScale;
            var image = shots[shot.Side, shot.Slot];
            if (image == null)
            {
                image = Graphic<Image>($"Trajectory {shot.Side}-{shot.Slot}");
                image.sprite = trajectory;
                shots[shot.Side, shot.Slot] = image;
            }
            image.color = defense ? DefenseShot : Color.red;
            image.rectTransform.anchoredPosition = Position(source) + direction * (.05f * projectedDistance);
            image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            image.rectTransform.sizeDelta = new Vector2(.1056f * projectedDistance, Mathf.Max(1f, .015f * worldScale));
            image.gameObject.SetActive(true);
            shotTimes[shot.Side, shot.Slot] = ShotDuration;
        }

        private void ShowExplosion(LegacyFpsMatchEvent entry)
        {
            if (particleStage == null && !CreateExplosion())
                return;
            explosion.SetActive(true);
            particles.Simulate(0f, withChildren: true, restart: true, fixedTimeStep: false);
            explosionImage.rectTransform.anchoredPosition = Position(new Vector2(entry.X, entry.Y));
            explosionImage.gameObject.SetActive(true);
            explosionTime = ExplosionDuration;
            RenderExplosion();
        }

        private bool CreateExplosion()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return false;
            var prefab = Resources.Load<GameObject>(Assets + "c4_explosion");
            var shader = Resources.Load<Shader>(Assets + "c4_composite");
            if (prefab == null || shader == null || !shader.isSupported)
                return false;
            particleStage = new GameObject("FPS C4 Particle Stage");
            particleStage.transform.position = new Vector3(1000f, 1000f, 1000f);
            explosion = Object.Instantiate(prefab, particleStage.transform, false);
            particles = explosion.GetComponent<ParticleSystem>();
            uint seed = 1;
            foreach (var system in explosion.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = system.main;
                main.playOnAwake = false;
                system.useAutoRandomSeed = false;
                system.randomSeed = seed++;
            }
            camera = new GameObject("Particle Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(particleStage.transform, false);
            camera.transform.localPosition = new Vector3(0f, 0f, -24f);
            camera.enabled = false;
            camera.cullingMask = 1 << ParticleLayer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.orthographic = true;
            camera.orthographicSize = 8f;
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            shadow = new RenderTexture(256, 256, 0, format);
            lit = new RenderTexture(256, 256, 0, format);
            composite = new Material(shader);
            composite.SetTexture("_WhiteTex", lit);
            explosionImage = Graphic<RawImage>("C4 Explosion");
            explosionImage.rectTransform.sizeDelta = Vector2.one * (16f * map.rect.width / 40f);
            explosionImage.texture = shadow;
            explosionImage.material = composite;
            return true;
        }

        private void RenderExplosion()
        {
            // Unity 5 particle materials write RGB only. The white/black difference recovers
            // coverage for the UI blend while keeping the original additive flash and sparks.
            var active = RenderTexture.active;
            try
            {
                camera.targetTexture = shadow;
                camera.backgroundColor = Color.black;
                camera.Render();
                camera.targetTexture = lit;
                camera.backgroundColor = Color.white;
                camera.Render();
            }
            finally
            {
                RenderTexture.active = active;
                camera.targetTexture = null;
            }
        }

        internal void Advance(float seconds)
        {
            for (int side = 0; side < 2; side++)
                for (int slot = 0; slot < 5; slot++)
                {
                    if (shotTimes[side, slot] <= 0)
                        continue;
                    shotTimes[side, slot] -= seconds;
                    if (shotTimes[side, slot] <= 0)
                        shots[side, slot].gameObject.SetActive(false);
                }
            if (explosionTime <= 0 || seconds <= 0)
                return;
            explosionTime -= seconds;
            if (explosionTime <= 0)
            {
                explosionImage.gameObject.SetActive(false);
                explosion.SetActive(false);
                return;
            }
            particles.Simulate(seconds, withChildren: true, restart: false, fixedTimeStep: false);
            RenderExplosion();
        }

        internal void Clear()
        {
            foreach (var shot in shots)
                if (shot != null)
                    shot.gameObject.SetActive(false);
            System.Array.Clear(shotTimes, 0, shotTimes.Length);
            if (explosionImage != null)
            {
                explosionImage.gameObject.SetActive(false);
                explosion.SetActive(false);
                explosionTime = 0;
            }
        }

        internal void Dispose()
        {
            if (particleStage == null)
                return;
            explosionImage.texture = null;
            explosionImage.material = null;
            Object.Destroy(particleStage);
            shadow.Release();
            lit.Release();
            Object.Destroy(shadow);
            Object.Destroy(lit);
            Object.Destroy(composite);
        }
    }
}
