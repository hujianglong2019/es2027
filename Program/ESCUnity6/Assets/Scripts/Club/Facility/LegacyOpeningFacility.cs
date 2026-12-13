using System;
using System.Collections.Generic;
using UnityEngine;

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

        internal void Show(Camera camera, Func<bool> modalOpen)
        {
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
                    return;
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
