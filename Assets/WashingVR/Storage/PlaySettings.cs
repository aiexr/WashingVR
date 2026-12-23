using System;
#if WASHING_QUEST
using WashingVR.Quest;
#else
using UnityEngine;
#endif
using WashingVR.Core;

namespace WashingVR.Storage
{
    [Serializable]
    public sealed class PlaySettings
    {
        public const float DefaultApproach = .75f;
        public const float MinHeight = -.55f, MaxHeight = .2f, DefaultHeight = -.032f;

#if !WASHING_QUEST
        [Range(.32f, .8f)]
#endif
        public float reach = .59f;
#if !WASHING_QUEST
        [Range(MinHeight, MaxHeight)]
#endif
        public float height = DefaultHeight;
#if !WASHING_QUEST
        [Range(-.3f, .3f)]
#endif
        public float horizontal;
#if !WASHING_QUEST
        [Range(.45f, 2.4f)]
#endif
        public float approachSeconds = DefaultApproach;
#if !WASHING_QUEST
        [Range(.6f, 1.6f)]
#endif
        public float sensitivity = 1;
        public const int MaxTapDistanceCm = 15;
        public int tapDistanceCm;
#if !WASHING_QUEST
        [Range(10, 100)]
#endif
        public int perfectMs = 45;
#if !WASHING_QUEST
        [Range(35, 220)]
#endif
        public int goodMs = 110;
#if !WASHING_QUEST
        [Range(-200, 200)]
#endif
        public int latencyMs;

        public PlayDisplay display = new PlayDisplay();

        const string Preferences = "WashingVR.play.v1";

        public void Load()
        {
#if WASHING_QUEST
            PlayerPrefs.LoadSettings(this);
#else
            if (PlayerPrefs.HasKey(Preferences))
                JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Preferences), this);
#endif
            tapDistanceCm = Math.Clamp(tapDistanceCm, 0, MaxTapDistanceCm);
            height = Mathf.Clamp(height, MinHeight, MaxHeight);
            approachSeconds = Mathf.Clamp(approachSeconds, .45f, 2.4f);
            goodMs = Mathf.Max(goodMs, perfectMs + 1);
        }

        public void Save()
        {
#if !WASHING_QUEST
            PlayerPrefs.SetString(Preferences, JsonUtility.ToJson(this));
#else
            PlayerPrefs.SaveSettings(this);
#endif
            PlayerPrefs.Save();
        }
    }
}
