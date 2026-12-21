// SPDX-License-Identifier: AGPL-3.0-only
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDK3.Components.Video;
using VRC.Udon.Common.Interfaces;

namespace NewYearEve
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class KtvDeck : UdonSharpBehaviour
    {
        public string[] titles, artists, keywords;
        public int[] seconds;
        public VRCUrl[] audio;
        public VRCAVProVideoPlayer player;
        public AudioSource speaker;
        public KtvWords words;
        public InputField query;
        public Text title, artist, byline, clock, state, page, pauseLabel, queueLabel;
        public Text[] rows;
        public Image progress;
        public GameObject browse, now;

        // The front entry is always the current track. Only the owner mutates the queue.
        [UdonSynced] private int[] tracks = new int[16];
        [UdonSynced] private string[] names = new string[16];
        [UdonSynced] private int count, generation, started, offset;
        [UdonSynced] private bool paused, awaitingOwner;
        private int applied = -1;
        private int[] matches;
        private int found, first;
        private bool listing, ready, loading;
        private float nextLoad, deadline, redraw, check;
        private string message = "";

        private void Start()
        {
            for (int i = 0; i < names.Length; i++) if (names[i] == null) names[i] = "";
            Search();
            if (count > 0) ShowNow();
            Apply();
        }

        public void Search()
        {
            if (matches == null) matches = new int[titles.Length];
            listing = false;
            first = 0;
            found = 0;
            string key = query.text.Trim().ToLower();
            for (int i = 0; i < titles.Length; i++)
                if (key == "" || keywords[i].Contains(key)) matches[found++] = i;
            Browse();
        }

        public void ListQueue() { listing = true; first = 0; Browse(); }
        public void ShowNow() { browse.SetActive(false); now.SetActive(true); }
        public void Previous() { first = Mathf.Max(0, first - rows.Length); Refresh(); }
        public void More() { if (first + rows.Length < (listing ? count : found)) first += rows.Length; Refresh(); }
        private void Browse() { now.SetActive(false); browse.SetActive(true); Refresh(); }

        private void Refresh()
        {
            int n = listing ? count : found;
            if (first >= n) first = 0;
            queueLabel.text = "已点  " + count;
            page.text = n == 0 ? (listing ? "队列为空" : "本期曲库未找到歌曲") :
                (first / rows.Length + 1) + " / " + ((n + rows.Length - 1) / rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                int k = first + i;
                rows[i].transform.parent.gameObject.SetActive(k < n);
                if (k >= n) continue;
                int id = listing ? tracks[k] : matches[k];
                string label = listing ? (k == 0 ? "播放中" : "" + k) : (Queued(id) ? "已点" : "＋ 点歌");
                rows[i].text = label + "     " + titles[id] + "  /  " + artists[id] + "     " +
                    Stamp(seconds[id]) + (listing ? "     " + names[k] + " 点播" : "");
            }
        }

        private bool Queued(int id)
        {
            for (int i = 0; i < count; i++) if (tracks[i] == id) return true;
            return false;
        }

        public void Row0() { Pick(0); }
        public void Row1() { Pick(1); }
        public void Row2() { Pick(2); }
        public void Row3() { Pick(3); }
        public void Row4() { Pick(4); }
        private void Pick(int i)
        {
            if (listing || first + i >= found) return;
            int id = matches[first + i];
            if (Queued(id)) { state.text = "这首歌已经在队列中"; return; }
            if (count >= tracks.Length) { state.text = "队列已满"; return; }
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(Enqueue), id);
            ShowNow();
        }

        [NetworkCallable(maxEventsPerSecond: 2)]
        public void Enqueue(int id)
        {
            if (!Networking.IsOwner(gameObject) || id < 0 || id >= titles.Length ||
                count >= tracks.Length || Queued(id)) return;
            VRCPlayerApi caller = NetworkCalling.CallingPlayer;
            if (!Utilities.IsValid(caller)) return;
            tracks[count] = id;
            names[count] = caller.displayName;
            count++;
            if (count == 1) Begin();
            else Publish();
        }

        private void Begin()
        {
            generation++;
            started = Networking.GetServerTimeInMilliseconds();
            offset = 0;
            paused = false;
            awaitingOwner = count > 0;
            Publish();
        }

        private int Position()
        {
            return offset + (paused || awaitingOwner ? 0 : Mathf.Max(0, Networking.GetServerTimeInMilliseconds() - started));
        }

        public void Toggle() { SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(Control), generation, false); }
        public void Skip() { SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(Control), generation, true); }
        public void Quieter() { speaker.volume = Mathf.Clamp01(speaker.volume - .1f); }
        public void Louder() { speaker.volume = Mathf.Clamp01(speaker.volume + .1f); }

        [NetworkCallable(maxEventsPerSecond: 2)]
        public void Control(int version, bool skip)
        {
            if (!Networking.IsOwner(gameObject) || count == 0 || generation != version) return;
            if (skip) { Advance(); return; }
            offset = Position();
            started = Networking.GetServerTimeInMilliseconds();
            paused = !paused;
            Publish();
        }

        private void Advance()
        {
            count--;
            for (int i = 0; i < count; i++) { tracks[i] = tracks[i+1]; names[i] = names[i+1]; }
            names[count] = "";
            Begin();
        }

        private void Publish() { RequestSerialization(); Apply(); }
        public override void OnDeserialization() { if (matches != null) Apply(); }

        private void Apply()
        {
            Refresh();
            pauseLabel.text = paused ? "继续" : "暂停";
            if (generation != applied)
            {
                applied = generation;
                ready = false;
                loading = false;
                player.Stop();
                message = "";
                progress.fillAmount = 0;
                words.SelectSong(count == 0 ? -1 : tracks[0]);
            }
            if (count == 0)
            {
                title.text = "岁暮音乐";
                artist.text = "二楼  /  KTV";
                byline.text = "等待点歌";
                state.text = "从曲库选择第一首歌";
                clock.text = "";
                return;
            }
            int id = tracks[0];
            title.text = titles[id];
            artist.text = artists[id];
            byline.text = names[0] + "  点播";
            state.text = count > 1 ? "下一首    " + titles[tracks[1]] + "  ·  " + names[1] : "队列中暂无下一首";
            if (ready)
            {
                if (paused || awaitingOwner) player.Pause();
                else if (!player.IsPlaying) player.Play();
            }
        }

        public override void OnVideoReady()
        {
            if (!loading || count == 0) return;
            loading = false;
            ready = true;
            if (awaitingOwner && Networking.IsOwner(gameObject)) StartClock();
            player.Play();
            player.SetTime(Position() * .001f);
            if (paused || awaitingOwner) player.Pause();
        }

        private void StartClock()
        {
            started = Networking.GetServerTimeInMilliseconds();
            awaitingOwner = false;
            RequestSerialization();
        }

        public override void OnOwnershipTransferred(VRCPlayerApi owner)
        {
            if (owner.isLocal && ready && awaitingOwner)
            {
                StartClock();
                Apply();
            }
        }

        public override void OnVideoError(VideoError error)
        {
            if (loading || ready) Fail("无法播放  " + error);
        }

        private void Fail(string reason)
        {
            ready = false;
            loading = false;
            message = reason;
            deadline = Time.time + 5;
            player.Stop();
        }

        public void Retry()
        {
            if (message != "") { message = ""; Apply(); }
        }

        private void Update()
        {
            if (count == 0 || matches == null) return;
            int id = tracks[0];
            float target = Position() * .001f;
            if (Networking.IsOwner(gameObject) && !paused && target >= seconds[id]) { Advance(); return; }
            if (message != "")
            {
                state.text = message + "  ·  检查网址权限或重试";
                if (Networking.IsOwner(gameObject) && !paused && Time.time >= deadline) Advance();
                return;
            }
            if (!ready)
            {
                clock.text = "载入中…";
                if (loading) { if (Time.time > deadline) Fail("载入超时"); return; }
                if (Time.time < nextLoad) return;
                loading = true;
                nextLoad = Time.time + 5.2f;
                deadline = Time.time + 25;
                player.LoadURL(audio[id]);
                return;
            }
            float t = player.GetTime();
            if (Time.time >= check && !awaitingOwner)
            {
                check = Time.time + 2;
                if (Mathf.Abs(t - target) > 1.2f) player.SetTime(target);
            }
            if (Time.time < redraw) return;
            redraw = Time.time + .033f;
            progress.fillAmount = t / seconds[id];
            string time = Stamp((int)t) + "  /  " + Stamp(seconds[id]);
            if (clock.text != time) clock.text = time;
            if (now.activeSelf) words.Tick((int)(t * 1000));
        }

        private string Stamp(int s) { return (s / 60) + ":" + (s % 60 < 10 ? "0" : "") + (s % 60); }
    }
}
