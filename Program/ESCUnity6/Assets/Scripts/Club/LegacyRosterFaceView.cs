using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    [DisallowMultipleComponent]
    public sealed class LegacyRosterFaceView : MonoBehaviour
    {
        [SerializeField] private Image head, hair, beard, brows, eyes, glasses;

        internal static LegacyRosterFaceView Bind(Transform root)
        {
            if (root.TryGetComponent(out LegacyRosterFaceView view))
                return view;
            view = root.gameObject.AddComponent<LegacyRosterFaceView>();
            view.head = root.Find("head").GetComponent<Image>();
            view.hair = root.Find("hair").GetComponent<Image>();
            view.beard = root.Find("bread").GetComponent<Image>();
            view.glasses = root.Find("glass").GetComponent<Image>();
            return view;
        }

        public void Show(string figure, string customFigure = "")
        {
            if (head == null || hair == null || beard == null || glasses == null)
                throw new InvalidOperationException($"Missing original face image bindings on '{name}'.");

            // The original roster template leaves both eye layers unbound and clones its glasses rect.
            if (brows == null)
                brows = CloneEyeLayer("Eyebrow", 2);
            if (eyes == null)
                eyes = CloneEyeLayer("Eyes", 3);

            if (customFigure.Length != 0)
            {
                head.preserveAspect = true;
                SetLayer(head, LegacyRosterPortraits.ResolvePlayer(customFigure));
                SetLayer(hair, null);
                SetLayer(beard, null);
                SetLayer(brows, null);
                SetLayer(eyes, null);
                SetLayer(glasses, null);
                return;
            }

            var face = LegacyRosterPortraits.ResolveFace(figure);
            SetLayer(head, face.Head);
            SetLayer(hair, face.Hair);
            SetLayer(beard, face.Beard);
            SetLayer(brows, face.Brows);
            SetLayer(eyes, face.Eyes);
            SetLayer(glasses, face.Glasses);
        }

        private Image CloneEyeLayer(string layerName, int siblingIndex)
        {
            var layer = Instantiate(glasses, glasses.transform.parent, false);
            layer.name = layerName;
            layer.rectTransform.localScale = Vector3.one;
            layer.transform.SetSiblingIndex(siblingIndex);
            return layer;
        }

        private static void SetLayer(Image image, Sprite sprite)
        {
            image.sprite = sprite;
            image.gameObject.SetActive(sprite != null);
        }
    }
}
