// SPDX-License-Identifier: AGPL-3.0-only
using UdonSharp;
using UnityEngine;

namespace NewYearEve
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class KaraokeLights : UdonSharpBehaviour
    {
        public KtvDeck deck;
        public GameObject analyzer;
        public MeshRenderer room;
        private Material strips;
        private float nextCheck, fade;
        private Vector4 last;

        private void Start()
        {
            // The same source material is shared by several rooms.
            strips = room.material;
            deck.lightTitle.transform.parent.gameObject.SetActive(true);
            deck.RefreshLights();
            UpdateLights();
        }

        private void Update()
        {
            if (Time.time >= nextCheck) UpdateLights();
        }

        private void UpdateLights()
        {
            bool inside = !deck.speaker.mute;
            float level = deck.brightnessSlider.value;
            bool music = inside && level > 0 && deck.rhythmEnabled && deck.speaker.volume > 0 &&
                         deck.IsMusicPlaying();
            nextCheck = Time.time + (inside ? .05f : .35f);
            if (music && !analyzer.activeSelf) analyzer.SetActive(true);
            fade = !inside || !deck.rhythmEnabled || level <= 0 ? 0 :
                Mathf.MoveTowards(fade, music ? 1 : 0, .12f);
            if (!music && fade == 0 && analyzer.activeSelf) analyzer.SetActive(false);
            Vector4 settings = new Vector4(level,deck.softLights ? 1 : 0,fade,1);
            if (settings == last) return;
            last = settings;
            strips.SetVector("_KtvLights",settings);
        }
    }
}
