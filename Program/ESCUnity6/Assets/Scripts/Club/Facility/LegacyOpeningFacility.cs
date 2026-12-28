using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningFacility : MonoBehaviour
    {
        private const string OpeningRoomRoot = "Build/Facility/SceneUnit/";
        private const int FacilityLayers = (1 << 9) | (1 << 10);
        // CameraSupport plus its parent offset in the original FacilityManager3D prefab.
        private static readonly Vector3 CameraOrigin = new(-28.3877f, 36.802661f, 16.286533f);
        private static readonly Quaternion CameraRotation = new(0.17829888f, 0.81966186f, -0.35169145f, 0.4155444f);

        [SerializeField] private Transform _trainingRoom, _bedRoom, _entertainmentRoom, _diningRoom;
        [SerializeField] private Transform _gym, _healthCenter, _mediaRoom, _peripheralProducts;
        [SerializeField] private float _initOrthographicSize, _minOrthographicSize, _maxOrthographicSize;

        private Camera facilityCamera;
        private Func<bool> blocksInput;
        private float zoom;
        private Vector2 pan;
        private Vector2 dragStart, panStart;
        private bool dragging;
        private readonly Dictionary<string, int> displayed = new(StringComparer.Ordinal);

        private LegacyOpeningLeague league;
        private LegacyFacilityPlayers players;
        private readonly List<Transform> computers = new();
        private readonly List<(int Id, string Figure, Animator Actor)> seated = new();
        private bool restoreLight;
        private AmbientMode previousMode;
        private Color previousSky;
        private float previousIntensity;

        internal void Show(Camera camera, Func<bool> modalOpen, LegacyOpeningLeague state)
        {
            league = state;
            players = Resources.Load<LegacyFacilityPlayers>("Build/Facility/ClubPlayers");
            if (players == null)
                throw new InvalidOperationException("Original club player models are missing.");

            // The original start scene uses flat ambient light. Leave other game modes untouched on exit.
            if (!restoreLight)
            {
                previousMode = RenderSettings.ambientMode;
                previousSky = RenderSettings.ambientSkyColor;
                previousIntensity = RenderSettings.ambientIntensity;
                restoreLight = true;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.7913603f, 0.875f, 0.7913603f, 0.2f);
            RenderSettings.ambientIntensity = 0.2f;
            facilityCamera = camera;
            blocksInput = modalOpen;
            zoom = _initOrthographicSize;
            facilityCamera.orthographic = true;
            facilityCamera.orthographicSize = zoom;
            facilityCamera.cullingMask = FacilityLayers;
            facilityCamera.transform.SetPositionAndRotation(CameraOrigin, CameraRotation);
            gameObject.SetActive(true);
        }

        internal void RefreshRooms(LegacyOpeningConstruction construction, int baseLevel)
        {
            ShowRoom("TrainingRoom", "TrainingRoom", _trainingRoom);
            ShowRoom("BedRoom", "BedRoom", _bedRoom);
            ShowRoom("EntertainmentRoom", "EntertainmentRoom", _entertainmentRoom);
            ShowRoom("DiningRoom", "DiningRoom", _diningRoom);
            ShowRoom("Gym", "GYMRoom", _gym);
            ShowRoom("HealthCenter", "HealthCenterRoom", _healthCenter);
            ShowRoom("Media", "MediaRoom", _mediaRoom);
            ShowRoom("PeripheralProducts", "PeripheralProductsRoom", _peripheralProducts);

            void ShowRoom(string id, string resource, Transform attachment)
            {
                int requested = construction.GetLevel(id);
                if (attachment == null || requested <= 0 || displayed.GetValueOrDefault(id) == requested)
                    return;
                for (int level = requested; level > 0; level--)
                {
                    var prefab = Resources.Load<GameObject>($"{OpeningRoomRoot}{resource}/Level{baseLevel}/{resource}{level}");
                    if (prefab == null)
                        continue;
                    foreach (Transform placeholder in attachment)
                    {
                        placeholder.gameObject.SetActive(false);
                        Destroy(placeholder.gameObject);
                    }
                    var room = Instantiate(prefab, attachment, false);
                    room.name = prefab.name;
                    room.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    room.transform.localScale = Vector3.one;
                    displayed[id] = requested;
                    if (id == "TrainingRoom")
                    {
                        ClearPlayers(0);
                        computers.Clear();
                        foreach (var item in room.GetComponentsInChildren<LegacyFacilityItem>(true))
                            if (item.Type == LegacyFacilityItem.ItemType.Computer)
                                computers.Add(item.transform);
                        RefreshPlayers();
                    }
                    return;
                }
            }
        }

        private void OnDisable()
        {
            if (!restoreLight)
                return;
            RenderSettings.ambientMode = previousMode;
            RenderSettings.ambientSkyColor = previousSky;
            RenderSettings.ambientIntensity = previousIntensity;
            restoreLight = false;
        }

        private void ClearPlayers(int from)
        {
            for (int i = seated.Count - 1; i >= from; i--)
            {
                var actor = seated[i].Actor;
                if (actor != null)
                {
                    actor.gameObject.SetActive(false);
                    Destroy(actor.gameObject);
                }
                seated.RemoveAt(i);
            }
        }

        private void RefreshPlayers()
        {
            if (league == null || computers.Count == 0)
                return;
            int seat = 0;
            AddTeam(league.PlayerTeam.Members);
            AddTeam(league.Reserves);
            ClearPlayers(seat);

            void AddTeam(IReadOnlyList<LegacyOpeningLeague.LeagueMember> members)
            {
                for (int index = 0; index < members.Count; index++)
                {
                    var member = members[index];
                    string figure = member.Draft.PlayerIdentity.Figure;
                    if (seat < seated.Count && seated[seat].Id == member.Id && seated[seat].Figure == figure)
                    {
                        seat++;
                        continue;
                    }
                    ClearPlayers(seat);
                    // FacilityManager3D ticks at 10:00. OnPlayerActionPosition uses the last PC for overflow.
                    var target = computers[Math.Min(seat, computers.Count - 1)];
                    var actor = players.Seat(transform, target, member.Id, figure);
                    if (actor == null)
                        continue;
                    seated.Add((member.Id, figure, actor));
                    seat++;
                }
            }
        }

        private void LateUpdate()
        {
            if (facilityCamera == null)
                return;
            if (blocksInput())
            {
                dragging = false;
                return;
            }

            RefreshPlayers();
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0)
                zoom = Mathf.Clamp(zoom - Mathf.Sign(wheel) * 0.5f, _minOrthographicSize, _maxOrthographicSize);

            Vector2 pointer = Input.mousePosition;
            if (Input.GetMouseButtonDown(1))
            {
                dragStart = pointer;
                panStart = pan;
                dragging = true;
            }
            if (!Input.GetMouseButton(1))
                dragging = false;
            if (dragging)
            {
                var movement = dragStart - pointer;
                pan = panStart + new Vector2(movement.x / Screen.width, movement.y / Screen.height) * (5f * zoom);
            }

            float range = (_maxOrthographicSize - zoom) * 2.5f;
            pan.x = Mathf.Clamp(pan.x, -range * facilityCamera.aspect, range * facilityCamera.aspect);
            pan.y = Mathf.Clamp(pan.y, -range, range);
            facilityCamera.orthographicSize = Mathf.Lerp(facilityCamera.orthographicSize, zoom, 0.1f);
            var offset = CameraRotation * new Vector3(pan.x, pan.y, 0);
            facilityCamera.transform.position = Vector3.Lerp(facilityCamera.transform.position, CameraOrigin + offset, 0.1f);
        }
    }
}
