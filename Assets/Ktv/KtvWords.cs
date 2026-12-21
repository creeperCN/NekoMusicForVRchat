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
        private float scroll;

        public void SelectSong(int index)
        {
            song = index;
            total = 0;
            focus = -2;
            art.texture = null;
            art.enabled = false;
            if (images != null) images.Dispose();
            images = null;
            for (int i = 0; i < lines.Length; i++) lines[i].text = "";
            lit.text = "";
            lines[2].text = song < 0 ? "选一首，大家一起听" : "正在读取歌词…";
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
            if (song >= 0 && result.Url.Get() == details[song].Get()) lines[2].text = "歌词暂不可用";
        }

        public override void OnStringLoadSuccess(IVRCStringDownload result)
        {
            if (song < 0 || result.Url.Get() != details[song].Get()) return;
            Parse(result.Result);
        }

        public void Parse(string json)
        {
            total = 0;
            focus = -2;
            lines[2].text = "纯音乐 · 暂无歌词";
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
                scroll = index == focus + 1 && focus >= 0 && Mathf.Abs(ms - lastTime) < 500 ? -82 : 0;
                focus = index;
                for (int i = 0; i < lines.Length; i++)
                {
                    int k = index + i - 2;
                    lines[i].text = k >= 0 && k < total ? texts[k] : "";
                }
                lit.text = lines[2].text;
                clip.sizeDelta = new Vector2(0, 68);
                if (index >= 0) Measure(parts[index]);
            }
            lastTime = ms;
            if (scroll != 0)
            {
                scroll = Mathf.Lerp(scroll, 0, .32f);
                if (Mathf.Abs(scroll) < .5f) scroll = 0;
            }
            for (int i = 0; i < lines.Length; i++)
                lines[i].rectTransform.anchoredPosition = new Vector2(0, (2-i)*82 + scroll);
            clip.anchoredPosition = new Vector2(0, scroll);
            if (index < 0) return;
            DataList words = parts[index];
            float width = 760;
            if (words != null && words.Count > 0 && words.Count <= 256 && widths[words.Count] > 0)
            {
                width = 0;
                for (int j = 0; j < words.Count; j++)
                {
                    DataDictionary w = words[j].DataDictionary;
                    float start = (float)w["startMs"].Double;
                    float end = (float)w["endMs"].Double;
                    width = Mathf.Lerp(widths[j], widths[j+1], (ms - start) / Mathf.Max(1, end - start));
                    if (ms < end) break;
                }
            }
            clip.sizeDelta = new Vector2(width, 68);
        }

        private void Measure(DataList words)
        {
            if (words == null || words.Count == 0 || words.Count > 256) return;
            widths[words.Count] = 0;
            string prefix = "";
            for (int j = 0; j < words.Count; j++)
            {
                DataToken item, start, end, value;
                if (!words.TryGetValue(j, TokenType.DataDictionary, out item) ||
                    !item.DataDictionary.TryGetValue("startMs", TokenType.Double, out start) ||
                    !item.DataDictionary.TryGetValue("endMs", TokenType.Double, out end) ||
                    !item.DataDictionary.TryGetValue("text", TokenType.String, out value)) return;
                prefix += value.String;
                measure.text = prefix;
                widths[j+1] = measure.preferredWidth;
            }
            if (prefix != lit.text) { widths[words.Count] = 0; return; }
            float scale = Mathf.Min(1, 760 / Mathf.Max(1, widths[words.Count]));
            for (int j = 1; j <= words.Count; j++) widths[j] *= scale;
        }
    }
}
