using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private RectTransform cupIntro;

        private void OpenPreparedDraft(LegacyOpeningMobaDraft draft)
        {
            if (draft.GameNumber == 1)
                PresentCupIntro(draft.Fixture, () => OpenDraft(draft));
            else
                OpenDraft(draft);
        }

        private void OpenPreparedVeto(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (league.NextFpsSeriesMap(fixture).HasValue || league.PendingFpsVeto(fixture) != null)
                OpenFpsMapDraft(fixture);
            else
                PresentCupIntro(fixture, () => OpenFpsMapDraft(fixture));
        }

        private void PresentCupIntro(LegacyOpeningLeague.PlayerFixture fixture, Action start)
        {
            if (cupIntro != null)
                return;
            // The original UILoadMoive has exactly two keys. Other tournaments
            // pass straight through, including later rounds of the Youth Cup.
            if (!fixture.IsCup || fixture.CompetitionId is not (501 or 1501) ||
                league.GetOpeningCupEdition(fixture.CompetitionId, currentDate.Year).FirstDay != currentDate ||
                Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                start();
                return;
            }

            var path = Path.Combine(Application.streamingAssetsPath, "cyec.mp4");
            if (!File.Exists(path))
            {
                start();
                return;
            }
            cupIntro = LegacyOpeningScheduleView.Rect("Youth Cup Intro", transform.parent, Vector2.zero, Vector2.one);
            cupIntro.gameObject.AddComponent<Image>().color = Color.black;
            var view = LegacyOpeningCareerMenu.Instantiate("UI/Club/cup_intro", cupIntro, "Youth Cup Film", funds.font);
            view.SetActive(true);
            var screen = view.GetComponent<RawImage>();
            screen.color = Color.black;
            var movie = view.AddComponent<VideoPlayer>();
            movie.playOnAwake = false;
            movie.isLooping = false;
            movie.audioOutputMode = VideoAudioOutputMode.None;
            movie.renderMode = VideoRenderMode.APIOnly;
            movie.source = VideoSource.Url;
            movie.url = path;
            StartCoroutine(PlayCupIntro(cupIntro, screen, movie, start));
        }

        private IEnumerator PlayCupIntro(RectTransform layer, RawImage screen, VideoPlayer movie, Action start)
        {
            bool done = false;
            movie.loopPointReached += _ => done = true;
            movie.errorReceived += (_, _) => done = true;
            movie.Play();
            // Failure or a stalled decoder must never strand the match behind a modal.
            double deadline = Time.realtimeSinceStartupAsDouble + 8;
            while (cupIntro == layer && !done && Time.realtimeSinceStartupAsDouble < deadline)
            {
                if (screen.texture == null && movie.texture != null)
                {
                    screen.texture = movie.texture;
                    screen.color = Color.white;
                }
                yield return null;
            }
            if (cupIntro != layer)
                yield break;
            CloseCupIntro();
            start();
        }

        private void CloseCupIntro()
        {
            if (cupIntro == null)
                return;
            var movie = cupIntro.GetComponentInChildren<VideoPlayer>();
            if (movie != null)
                movie.Stop();
            cupIntro.gameObject.SetActive(false);
            Destroy(cupIntro.gameObject);
            cupIntro = null;
        }
    }
}
