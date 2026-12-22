using System;
using UnityEngine;
using WashingVR.Core;

namespace WashingVR.Storage
{
    [Serializable]
    public sealed class PlaySettings
    {
        [Range(.32f, .8f)] public float reach = .59f;
        [Range(-.55f, .2f)] public float height = -.032f;
        [Range(-.3f, .3f)] public float horizontal;
        [Range(.45f, 2.4f)] public float approachSeconds = 1.25f;
        [Range(.6f, 1.6f)] public float sensitivity = 1;
        [Range(10, 100)] public int perfectMs = 45;
        [Range(35, 220)] public int goodMs = 110;
        [Range(-200, 200)] public int latencyMs;

        public PlayDisplay display = new PlayDisplay();

        const string Preferences = "WashingVR.play.v1";

        public void Load()
        {
            if (PlayerPrefs.HasKey(Preferences))
                JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Preferences), this);
            approachSeconds = Mathf.Clamp(approachSeconds, .45f, 2.4f);
            goodMs = Mathf.Max(goodMs, perfectMs + 1);
        }

        public void Save()
        {
            PlayerPrefs.SetString(Preferences, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }
    }
}
