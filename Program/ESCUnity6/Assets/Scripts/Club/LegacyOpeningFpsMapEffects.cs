using System.Collections.Generic;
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
        private readonly List<ParticleEffect> utilityEffects = new();
        private GameObject particleStage;
        private Camera camera;
        private ParticleEffect c4;
        private int nextParticleSlot;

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

        internal bool HoldingRound => c4 != null && c4.Remaining > ExplosionDuration - 1f;

        internal void Play(LegacyFpsMatchFrame frame)
        {
            foreach (var entry in frame.Events)
            {
                if (entry.Kind == LegacyFpsMatchEventKind.Shot)
                    ShowShot(entry, (entry.Side == 0) == frame.FirstOnDefense);
                else if (entry.Kind == LegacyFpsMatchEventKind.BombExploded)
                    ShowExplosion(entry);
                else if (entry.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                    ShowUtility(entry);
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
            c4 ??= CreateEffect("c4_explosion", "C4 Explosion");
            c4?.Show(this, Position(new Vector2(entry.X, entry.Y)), ExplosionDuration);
        }

        internal void ShowUtility(LegacyFpsMatchEvent entry, bool preview = false)
        {
            var settings = entry.Utility switch
            {
                LegacyFpsUtility.Flashbang => (asset: "flashbang_landing", label: "Flashbang landing", duration: 1f),
                LegacyFpsUtility.Grenade => (asset: "grenade_landing", label: "Grenade landing", duration: 1f),
                LegacyFpsUtility.Smoke => (asset: "smoke_landing", label: "Smoke landing", duration: 5f),
                _ => default
            };
            if (settings.asset == null)
                return;

            var effect = utilityEffects.Find(item => item.Asset == settings.asset && item.Remaining <= 0);
            if (effect == null)
            {
                effect = CreateEffect(settings.asset, settings.label);
                if (effect == null)
                    return;
                utilityEffects.Add(effect);
            }
            effect.Show(this, Position(new Vector2(entry.TargetX, entry.TargetY)), settings.duration);
            // A paused seek will never advance from the empty first emission. Preview just the selected
            // effect, without advancing the match clock or playing other events that landed on this tick.
            if (preview)
                effect.Advance(this, .13f);
        }

        private ParticleEffect CreateEffect(string asset, string label)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return null;
            var prefab = Resources.Load<GameObject>(Assets + asset);
            var shader = Resources.Load<Shader>(Assets + "c4_composite");
            if (prefab == null || shader == null || !shader.isSupported)
                return null;

            if (particleStage == null)
            {
                particleStage = new GameObject("FPS Particle Stage");
                particleStage.transform.position = new Vector3(1000f, 1000f, 1000f);
                camera = new GameObject("Particle Camera", typeof(Camera)).GetComponent<Camera>();
                camera.transform.SetParent(particleStage.transform, false);
                camera.enabled = false;
                camera.cullingMask = 1 << ParticleLayer;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.orthographic = true;
                camera.orthographicSize = 8f;
            }

            var source = Object.Instantiate(prefab, particleStage.transform, false);
            // Keep each particle system outside the camera frustum for the other landings.
            source.transform.localPosition = new Vector3(nextParticleSlot++ * 32f, 0f, 0f);
            var overlay = Graphic<RawImage>(label);
            overlay.rectTransform.sizeDelta = Vector2.one * (16f * map.rect.width / 40f);
            return new ParticleEffect(asset, source, overlay, shader);
        }

        private void Render(ParticleEffect effect)
        {
            // Preserve coverage for both additive and alpha-blended legacy particle materials.
            var active = RenderTexture.active;
            try
            {
                camera.transform.localPosition = effect.Source.transform.localPosition + new Vector3(0f, 0f, -24f);
                camera.targetTexture = effect.Dark;
                camera.backgroundColor = Color.black;
                camera.Render();
                camera.targetTexture = effect.Light;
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
            c4?.Advance(this, seconds);
            foreach (var effect in utilityEffects)
                effect.Advance(this, seconds);
        }

        internal void Clear()
        {
            foreach (var shot in shots)
                if (shot != null)
                    shot.gameObject.SetActive(false);
            System.Array.Clear(shotTimes, 0, shotTimes.Length);
            c4?.Clear();
            ClearUtility();
        }

        internal void ClearUtility()
        {
            foreach (var effect in utilityEffects)
                effect.Clear();
        }

        internal void Dispose()
        {
            Clear();
            c4?.Dispose();
            c4 = null;
            foreach (var effect in utilityEffects)
                effect.Dispose();
            utilityEffects.Clear();
            if (particleStage != null)
            {
                particleStage.SetActive(false);
                Object.Destroy(particleStage);
                particleStage = null;
            }
        }

        private sealed class ParticleEffect
        {
            internal string Asset { get; }
            internal GameObject Source { get; }
            internal RenderTexture Dark { get; }
            internal RenderTexture Light { get; }
            internal float Remaining { get; private set; }
            private readonly RawImage overlay;
            private readonly ParticleSystem particles;
            private readonly Material composite;

            internal ParticleEffect(string asset, GameObject source, RawImage overlay, Shader shader)
            {
                Asset = asset;
                Source = source;
                this.overlay = overlay;
                particles = source.GetComponent<ParticleSystem>();
                uint seed = 1;
                foreach (var system in source.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main = system.main;
                    main.playOnAwake = false;
                    system.useAutoRandomSeed = false;
                    system.randomSeed = seed++;
                }
                var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                    ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
                Dark = new RenderTexture(256, 256, 0, format);
                Light = new RenderTexture(256, 256, 0, format);
                composite = new Material(shader);
                composite.SetTexture("_WhiteTex", Light);
                overlay.texture = Dark;
                overlay.material = composite;
                Clear();
            }

            internal void Show(LegacyOpeningFpsMapEffects host, Vector2 position, float duration)
            {
                Remaining = duration;
                Source.SetActive(true);
                particles.Simulate(0f, withChildren: true, restart: true, fixedTimeStep: false);
                overlay.rectTransform.anchoredPosition = position;
                overlay.gameObject.SetActive(true);
                host.Render(this);
            }

            internal void Advance(LegacyOpeningFpsMapEffects host, float seconds)
            {
                if (Remaining <= 0 || seconds <= 0)
                    return;
                Remaining -= seconds;
                if (Remaining <= 0)
                {
                    Clear();
                    return;
                }
                particles.Simulate(seconds, withChildren: true, restart: false, fixedTimeStep: false);
                host.Render(this);
            }

            internal void Clear()
            {
                Remaining = 0;
                Source.SetActive(false);
                overlay.gameObject.SetActive(false);
            }

            internal void Dispose()
            {
                overlay.texture = null;
                overlay.material = null;
                Dark.Release();
                Light.Release();
                Object.Destroy(Dark);
                Object.Destroy(Light);
                Object.Destroy(composite);
            }
        }
    }
}
