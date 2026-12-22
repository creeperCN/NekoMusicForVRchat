// SPDX-License-Identifier: AGPL-3.0-only
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Data;
using VRC.SDK3.Image;
using VRC.SDK3.StringLoading;
using VRC.Udon.Common.Interfaces;

namespace NewYearEve
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class KtvWords : UdonSharpBehaviour
    {
        public VRCUrl[] details, covers;
        public RawImage art, ambient;
        public Text[] lines;
        public Text lit, measure;
        public RectTransform clip;
        private VRCImageDownloader images;
        private int song = -1, total, focus = -2, lastTime;
        private int[] starts = new int[1024];
        private string[] texts = new string[1024];
        private DataList[] parts = new DataList[1024];
        private float[] widths = new float[257];
        private float[] wordStarts = new float[256], wordEnds = new float[256];
        private int wordCount, wordIndex;
        private float scrollStart;
        private bool scrolling;
        private int hint;
        private string[] messages = { "选一首，大家一起听", "正在读取歌词…", "歌词暂不可用", "纯音乐 · 暂无歌词" };

        public void SetMessages(string idle, string loading, string error, string instrumental)
        {
            messages[0] = idle;
            messages[1] = loading;
            messages[2] = error;
            messages[3] = instrumental;
            if (total == 0) lines[2].text = messages[hint];
        }

        private void ShowHint(int index)
        {
            hint = index;
            lines[2].text = messages[index];
        }

        private void PlaceLines(float offset)
        {
            for (int i=0;i<lines.Length;i++)
                lines[i].rectTransform.anchoredPosition = new Vector2(0,(2-i)*98 + offset);
            clip.anchoredPosition = new Vector2(0,offset);
        }

        private void ClearLyrics()
        {
            for (int i=0;i<total;i++)
            {
                parts[i] = null;
                texts[i] = null;
            }
            total = 0;
            focus = -2;
            scrolling = false;
            PlaceLines(0);
            for (int i = 0; i < lines.Length; i++) lines[i].text = "";
            lit.text = "";
            clip.sizeDelta = new Vector2(0,68);
            wordCount = wordIndex = 0;
        }

        public void SelectSong(int index)
        {
            song = index;
            ClearLyrics();
            art.texture = null;
            art.enabled = false;
            if (images != null) images.Dispose();
            images = null;
            ShowHint(song < 0 ? 0 : 1);
            if (song < 0) return;
            images = new VRCImageDownloader();
            images.DownloadImage(covers[song], null, (IUdonEventReceiver)this);
            VRCStringDownloader.LoadUrl(details[song], (IUdonEventReceiver)this);
        }

        private void OnDestroy() { if (images != null) images.Dispose(); }
        public override void OnImageLoadSuccess(IVRCImageDownload result)
        {
            if (song < 0 || result.Url.Get() != covers[song].Get()) return;
            art.texture = result.Result;
            // Backdrop stays a solid dark UI panel; do not assign album art to it.
            // (The custom atmosphere shader was not reliable in VRChat and leaked the cover full-screen.)
            art.enabled = true;
        }

        public override void OnStringLoadError(IVRCStringDownload result)
        {
            if (song >= 0 && result.Url.Get() == details[song].Get()) ShowHint(2);
        }

        public override void OnStringLoadSuccess(IVRCStringDownload result)
        {
            if (song < 0 || result.Url.Get() != details[song].Get()) return;
            Parse(result.Result);
        }

        public void Parse(string json)
        {
            ClearLyrics();
            ShowHint(3);
            DataToken root, data, rich, list, lrc;
            if (!VRCJson.TryDeserializeFromJson(json, out root) || root.TokenType != TokenType.DataDictionary ||
                !root.DataDictionary.TryGetValue("data", TokenType.DataDictionary, out data)) return;
            if (data.DataDictionary.TryGetValue("lyricsRich", TokenType.DataDictionary, out rich) &&
                rich.DataDictionary.TryGetValue("lines", TokenType.DataList, out list))
            {
                DataList source = list.DataList;
                for (int i = 0; i < source.Count && i < starts.Length; i++)
                {
                    DataToken entry, start, text, words;
                    if (!source.TryGetValue(i, TokenType.DataDictionary, out entry)) continue;
                    DataDictionary d = entry.DataDictionary;
                    if (!d.TryGetValue("startMs", TokenType.Double, out start) ||
                        !d.TryGetValue("text", TokenType.String, out text)) continue;
                    Add((int)start.Double, text.String, d.TryGetValue("words", TokenType.DataList, out words) ? words.DataList : null);
                }
            }
            if (total == 0 && data.DataDictionary.TryGetValue("lyrics", TokenType.String, out lrc))
            {
                string[] rows = lrc.String.Split('\n');
                for (int i = 0; i < rows.Length && total < starts.Length; i++)
                {
                    string row = rows[i].Trim();
                    int colon = row.IndexOf(":"), end = row.IndexOf("]");
                    if (!row.StartsWith("[") || colon < 2 || end <= colon + 1) continue;
                    int min, sec, frac;
                    string[] fields = row.Substring(colon + 1, end - colon - 1).Split('.');
                    if (!int.TryParse(row.Substring(1, colon - 1), out min) || !int.TryParse(fields[0], out sec)) continue;
                    frac = 0;
                    if (fields.Length > 1) int.TryParse((fields[1] + "000").Substring(0, 3), out frac);
                    Add(min * 60000 + sec * 1000 + frac, row.Substring(end + 1), null);
                }
            }
        }

        private void Add(int time, string value, DataList words)
        {
            if (value.Trim() == "" || (total > 0 && starts[total-1] > time)) return;
            starts[total] = time;
            texts[total] = value;
            parts[total++] = words;
        }

        public void Tick(int ms)
        {
            if (total == 0) return;
            int index = Mathf.Max(-1, focus);
            while (index >= 0 && starts[index] > ms) index--;
            while (index + 1 < total && starts[index+1] <= ms) index++;
            if (focus != index)
            {
                scrolling = index == focus + 1 && focus >= 0 && Mathf.Abs(ms - lastTime) < 500;
                scrollStart = Time.time;
                if (!scrolling) PlaceLines(0);
                focus = index;
                for (int i = 0; i < lines.Length; i++)
                {
                    int k = index + i - 2;
                    lines[i].text = k >= 0 && k < total ? texts[k] : "";
                }
                lit.text = lines[2].text;
                clip.sizeDelta = new Vector2(0, 68);
                wordCount = wordIndex = 0;
                if (index >= 0) Measure(parts[index]);
            }
            lastTime = ms;
            if (scrolling)
            {
                float phase = Mathf.Clamp01((Time.time-scrollStart)/.32f);
                PlaceLines(Mathf.SmoothStep(-98,0,phase));
                scrolling = phase < 1;
            }
            if (index < 0) return;
            float width = 760;
            if (wordCount > 0)
            {
                // Rewind within the same line when the listener seeks backwards.
                while (wordIndex > 0 && ms < wordEnds[wordIndex-1]) wordIndex--;
                while (wordIndex+1 < wordCount && ms >= wordEnds[wordIndex]) wordIndex++;
                float start = wordStarts[wordIndex];
                width = Mathf.Lerp(widths[wordIndex], widths[wordIndex+1],
                    (ms-start) / Mathf.Max(1, wordEnds[wordIndex]-start));
            }
            if (clip.sizeDelta.x != width) clip.sizeDelta = new Vector2(width, 68);
        }

        private void Measure(DataList words)
        {
            if (words == null || words.Count == 0 || words.Count > 256) return;
            string prefix = "";
            for (int j = 0; j < words.Count; j++)
            {
                DataToken item, start, end, value;
                if (!words.TryGetValue(j, TokenType.DataDictionary, out item) ||
                    !item.DataDictionary.TryGetValue("startMs", TokenType.Double, out start) ||
                    !item.DataDictionary.TryGetValue("endMs", TokenType.Double, out end) ||
                    !item.DataDictionary.TryGetValue("text", TokenType.String, out value)) return;
                wordStarts[j] = (float)start.Double;
                wordEnds[j] = (float)end.Double;
                if (wordEnds[j] <= wordStarts[j] || (j > 0 && wordEnds[j] < wordEnds[j-1])) return;
                prefix += value.String;
                measure.text = prefix;
                widths[j+1] = measure.preferredWidth;
            }
            if (prefix != lit.text || widths[words.Count] <= 0) return;
            wordCount = words.Count;
            float scale = Mathf.Min(1, 760 / Mathf.Max(1, widths[words.Count]));
            for (int j = 1; j <= words.Count; j++) widths[j] *= scale;
        }
    }
}
