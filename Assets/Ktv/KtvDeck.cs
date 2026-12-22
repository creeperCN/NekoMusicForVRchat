// SPDX-License-Identifier: AGPL-3.0-only
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Components;
using VRC.SDK3.Data;
using VRC.SDK3.StringLoading;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDK3.Components.Video;
using VRC.Udon.Common.Interfaces;

namespace NewYearEve
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
    public class KtvDeck : UdonSharpBehaviour
    {
        public string[] titles, artists;
        public int[] seconds, songIds;
        public VRCUrl[] playUrls;
        public VRCAVProVideoPlayer player;
        public AudioSource speaker;
        public KtvWords words;
        public VRCUrlInputField onlineInput;
        public VRCUrl prefix;
        public Text title, artist, byline, clock, state, page, pauseLabel, queueLabel;
        public Text[] rows;
        public Slider seekSlider, volumeSlider;
        public Text volumeLabel, immersionLabel, skipLabel;
        [UdonSynced] private int seekVersion;
        private int appliedSeek;
        private bool updatingSlider, immersive;
        private bool editingSearch, cancelingSearch;
        private Vector3 searchOrigin;
        private float commitAt, skipUntil, announceUntil, nextMix;
        public GameObject browse, now;
        public Text[] tabs;
        public RectTransform marker;
        private float tabFrom, tabTo, tabStart;
        private bool sliding;
        private int displayedSecond = -1, searchPage;

        private void SelectTab(int index)
        {
            if (!Utilities.IsValid(marker)) return;
            for (int i=0;i<tabs.Length;i++)
                tabs[i].color = i==index ? new Color(1f,.75f,.44f) : Color.white;
            tabFrom = marker.anchoredPosition.x;
            tabTo = 162 + 210 * index;
            tabStart = Time.time;
            sliding = startedUi && tabFrom != tabTo;
            if (!sliding) marker.anchoredPosition = new Vector2(tabTo,390);
        }

        // The front entry is always the current track. Only the owner mutates the queue.
        [UdonSynced] private int[] tracks = new int[16];
        [UdonSynced] private string[] names = new string[16];
        [UdonSynced] private int count, generation, started, offset;
        [UdonSynced] private bool paused, awaitingOwner;
        private int applied = -1;
        private int[] matches = new int[50], lengths = new int[50];
        private string[] resultTitles = new string[50], resultArtists = new string[50];
        private bool[] available = new bool[50];
        private int found, first;
        private bool listing, ready, loading, startedUi;
        private float nextLoad, deadline, redraw, check, nextSearch, searchTimeout;
        private string message = "", awaiting = "", status = "";
        [UdonSynced] private string[] queuedTitles = new string[16], queuedArtists = new string[16];
        [UdonSynced] private int[] durations = new int[16];

        private void Start()
        {
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == null) names[i] = "";
                if (queuedTitles[i] == null) queuedTitles[i] = "";
                if (queuedArtists[i] == null) queuedArtists[i] = "";
            }
            if (playUrls == null || playUrls.Length == 0)
            {
                state.text = "请使用 KTV 构建工具生成播放地址";
                return;
            }
            startedUi = true;
            Picks();
            if (count > 0) ShowNow();
            Apply();
        }

        public void Picks()
        {
            awaiting = "";
            status = "";
            first = searchPage = 0;
            found = Mathf.Min(titles.Length, matches.Length);
            for (int i=0; i<found; i++)
            {
                matches[i] = songIds[i];
                resultTitles[i] = titles[i];
                resultArtists[i] = artists[i];
                lengths[i] = seconds[i];
                available[i] = true;
            }
            OpenLibrary();
        }

        public void OpenLibrary()
        {
            CancelSearchEdit();
            if (listing) first = searchPage;
            listing = false;
            Browse();
        }

        public void BeginSearchEdit()
        {
            if (!browse.activeSelf) return;
            if (listing)
            {
                listing = false;
                first = searchPage;
                Browse();
            }
            onlineInput.SetUrl(prefix);
            editingSearch = true;
            if (Utilities.IsValid(Networking.LocalPlayer))
                searchOrigin = Networking.LocalPlayer.GetPosition();
        }

        private bool Walking()
        {
            if (!Utilities.IsValid(Networking.LocalPlayer)) return false;
            return HasMoved(Networking.LocalPlayer.GetPosition() - searchOrigin, Networking.LocalPlayer.GetVelocity());
        }

        private bool HasMoved(Vector3 delta, Vector3 velocity)
        {
            // Ignore vertical motion and small tracking jitter. Do not filter letters in pinyin.
            delta.y = 0;
            velocity.y = 0;
            return delta.sqrMagnitude > .01f || velocity.sqrMagnitude > .09f;
        }

        private void CancelSearchEdit()
        {
            // Deactivation also invokes onEndEdit. Never submit a canceled query.
            cancelingSearch = true;
            editingSearch = false;
            if (onlineInput.isFocused) onlineInput.DeactivateInputField();
            onlineInput.SetUrl(prefix);
            cancelingSearch = false;
        }

        public void EndSearchEdit()
        {
            if (cancelingSearch || !editingSearch) return;
            bool moved = Walking();
            editingSearch = false;
            if (moved) { onlineInput.SetUrl(prefix); return; }
            VRCUrl url = onlineInput.GetUrl();
            if (VRCUrl.IsNullOrEmpty(url) || !url.Get().StartsWith(prefix.Get()))
            {
                onlineInput.SetUrl(prefix);
                return;
            }
            if (url.Get() != prefix.Get()) Search();
        }

        public void Search()
        {
            if (!startedUi || !browse.activeSelf) return;
            if (listing) OpenLibrary();
            VRCUrl url = onlineInput.GetUrl();
            string input = VRCUrl.IsNullOrEmpty(url) ? "" : url.Get();
            if (!input.StartsWith(prefix.Get()) || input.Substring(prefix.Get().Length).Trim().Length == 0)
            {
                onlineInput.SetUrl(prefix);
                page.text = "请在网址末尾输入关键词";
                return;
            }
            if (awaiting == input) return;
            if (Time.time < nextSearch) { page.text = "请稍后再搜"; return; }
            nextSearch = Time.time + 5.1f;
            searchTimeout = Time.time + 25;
            awaiting = input;
            status = "正在搜索全库…";
            first = found = 0;
            Refresh();
            VRCStringDownloader.LoadUrl(url, (IUdonEventReceiver)this);
        }

        public override void OnStringLoadSuccess(IVRCStringDownload result)
        {
            if (result.Url.Get() != awaiting) return;
            awaiting = "";
            ParseResults(result.Result);
        }

        public override void OnStringLoadError(IVRCStringDownload result)
        {
            if (result.Url.Get() != awaiting) return;
            awaiting = "";
            status = result.ErrorCode == 429 ? "请求频繁，请稍后再搜" : "搜索失败，请检查网址权限";
            Refresh();
        }

        public void ParseResults(string json)
        {
            found = 0;
            searchPage = 0;
            if (!listing) first = 0;
            status = "搜索响应异常";
            DataToken data, list;
            if (VRCJson.TryDeserializeFromJson(json, out data) && data.TokenType == TokenType.DataDictionary &&
                data.DataDictionary.TryGetValue("results", TokenType.DataList, out list))
            {
                status = "没有匹配的歌曲";
                DataList songs = list.DataList;
                for (int i = 0; i < songs.Count && i < 50; i++)
                {
                    DataToken entry, id, name, singer, length, allowed;
                    if (!songs.TryGetValue(i, TokenType.DataDictionary, out entry)) continue;
                    DataDictionary row = entry.DataDictionary;
                    if (!row.TryGetValue("id", TokenType.Double, out id) ||
                        !row.TryGetValue("title", TokenType.String, out name) ||
                        !row.TryGetValue("artist", TokenType.String, out singer) ||
                        !row.TryGetValue("seconds", TokenType.Double, out length) ||
                        !row.TryGetValue("playable", TokenType.Boolean, out allowed)) continue;
                    int number = (int)id.Double;
                    if (number <= 0 || number != id.Double) continue;
                    matches[found] = number;
                    resultTitles[found] = name.String;
                    resultArtists[found] = singer.String;
                    lengths[found] = (int)length.Double;
                    available[found] = allowed.Boolean && ValidSong(number, name.String, singer.String, lengths[found]);
                    found++;
                }
            }
            Refresh();
        }

        public void ListQueue()
        {
            CancelSearchEdit();
            if (!listing) searchPage = first;
            listing = true;
            first = 0;
            Browse();
        }
        public void ShowNow() { CancelSearchEdit(); browse.SetActive(false); now.SetActive(true); SelectTab(0); }
        public void Previous() { first = Mathf.Max(0, first - rows.Length); Refresh(); }
        public void More() { if (first + rows.Length < (listing ? count : found)) first += rows.Length; Refresh(); }
        private void Browse() { now.SetActive(false); browse.SetActive(true); SelectTab(listing ? 2 : 1); Refresh(); }

        private void Refresh()
        {
            int n = listing ? count : found;
            if (first >= n) first = 0;
            queueLabel.text = "已点  " + count;
            page.text = n == 0 ? (listing ? "队列为空" : status) :
                (first / rows.Length + 1) + " / " + ((n + rows.Length - 1) / rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                int k = first + i;
                rows[i].transform.parent.gameObject.SetActive(k < n);
                if (k >= n) continue;
                int id = listing ? tracks[k] : matches[k];
                bool enabledRow = listing || available[k];
                rows[i].color = enabledRow ? Color.white : Color.gray;
                string label = !enabledRow ? (id >= playUrls.Length ? "需更新" : "不可播") : listing ? (k == 0 ? "播放中" : "" + k) : (Queued(id) ? "已点" : "＋ 点歌");
                rows[i].text = label + "     " + (listing ? queuedTitles[k] : resultTitles[k]) + "  /  " + (listing ? queuedArtists[k] : resultArtists[k]) + "     " +
                    Stamp(listing ? durations[k] : lengths[k]) + (listing ? "     " + names[k] + " 点播" : "");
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
            if (!browse.activeSelf || listing || first + i >= found) return;
            int k = first + i;
            if (!available[k]) return;
            int id = matches[k];
            if (Queued(id)) { state.text = "这首歌已经在队列中"; return; }
            if (count >= tracks.Length) { state.text = "队列已满"; return; }
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(Enqueue), id, resultTitles[k], resultArtists[k], lengths[k]);
            ShowNow();
        }

        private bool ValidSong(int id, string trackName, string singer, int duration)
        {
            return id > 0 && id < playUrls.Length && !string.IsNullOrEmpty(trackName) &&
                trackName.Length <= 64 && trackName.Trim().Length > 0 && singer != null &&
                singer.Length <= 48 && duration > 0 && duration <= 86400;
        }

        [NetworkCallable(maxEventsPerSecond: 2)]
        public void Enqueue(int id, string trackName, string singer, int duration)
        {
            if (!Networking.IsOwner(gameObject) || !ValidSong(id, trackName, singer, duration) ||
                count >= tracks.Length || Queued(id)) return;
            VRCPlayerApi caller = NetworkCalling.CallingPlayer;
            if (!Utilities.IsValid(caller)) return;
            tracks[count] = id;
            queuedTitles[count] = trackName;
            queuedArtists[count] = singer;
            durations[count] = duration;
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
        public void Skip()
        {
            if (count == 0) return;
            if (Time.time >= skipUntil)
            {
                skipUntil = Time.time + 3;
                skipLabel.text = count > 1 ? "确认切歌" : "确认结束";
                return;
            }
            ResetSkip();
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(Control), generation, true);
        }

        private void ResetSkip()
        {
            skipUntil = 0;
            skipLabel.text = "切歌";
        }

        public void AdjustVolume()
        {
            volumeLabel.text = "音量 " + Mathf.RoundToInt(volumeSlider.value * 100) + "%";
            Mix();
        }

        public void ToggleImmersion()
        {
            immersive = !immersive;
            immersionLabel.text = immersive ? "沉浸声 开" : "沉浸声 关";
            speaker.spatialBlend = immersive ? 0f : 1f;
            Mix();
        }

        private void Mix()
        {
            float gain = volumeSlider.value;
            // Keep stereo local to the same listening area as the room speaker.
            if (immersive && Utilities.IsValid(Networking.LocalPlayer))
            {
                float distance = Vector3.Distance(Networking.LocalPlayer.GetPosition(), speaker.transform.position);
                gain *= 1f - Mathf.InverseLerp(speaker.minDistance, speaker.maxDistance, distance);
            }
            speaker.volume = gain;
            nextMix = Time.time + .1f;
        }

        private void ShowProgress(float value)
        {
            updatingSlider = true;
            seekSlider.value = value;
            updatingSlider = false;
        }

        public void Scrub()
        {
            if (updatingSlider || !ready || count == 0 || awaitingOwner) return;
            // Coalesce slider changes so a drag does not flood the owner.
            commitAt = Time.time + .28f;
            displayedSecond = -1;
            clock.text = Stamp((int)(seekSlider.value * durations[0])) + "  /  " + Stamp(durations[0]);
        }

        [NetworkCallable(maxEventsPerSecond: 3)]
        public void Seek(int version, int milliseconds)
        {
            if (!Networking.IsOwner(gameObject) || version != generation || count == 0 || awaitingOwner) return;
            offset = Mathf.Clamp(milliseconds, 0, durations[0] * 1000 - 1);
            started = Networking.GetServerTimeInMilliseconds();
            seekVersion++;
            Publish();
        }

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
            for (int i = 0; i < count; i++)
            {
                tracks[i] = tracks[i+1];
                names[i] = names[i+1];
                queuedTitles[i] = queuedTitles[i+1];
                queuedArtists[i] = queuedArtists[i+1];
                durations[i] = durations[i+1];
            }
            queuedTitles[count] = queuedArtists[count] = "";
            names[count] = "";
            Begin();
        }

        private void Publish() { RequestSerialization(); Apply(); }
        public override void OnDeserialization() { if (startedUi) Apply(); }

        private void Apply()
        {
            Refresh();
            pauseLabel.text = paused ? "继续" : "暂停";
            if (generation != applied)
            {
                announceUntil = applied >= 0 && count > 0 ? Time.time + 4 : 0;
                applied = generation;
                appliedSeek = seekVersion;
                commitAt = 0;
                displayedSecond = -1;
                ResetSkip();
                seekSlider.interactable = false;
                ready = false;
                loading = false;
                player.Stop();
                message = "";
                ShowProgress(0);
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
            title.text = queuedTitles[0];
            artist.text = queuedArtists[0];
            byline.text = names[0] + "  点播";
            ShowQueueStatus();
            seekSlider.interactable = ready && !awaitingOwner;
            if (appliedSeek != seekVersion)
            {
                appliedSeek = seekVersion;
                check = Time.time + 2;
                if (ready) player.SetTime(Position() * .001f);
            }
            if (ready)
            {
                if (paused || awaitingOwner) player.Pause();
                else if (!player.IsPlaying) player.Play();
            }
        }

        private void ShowQueueStatus()
        {
            if (Time.time < announceUntil)
            {
                state.text = "正在切换    " + queuedTitles[0] + "  ·  " + names[0] + " 点播";
                return;
            }
            state.text = count > 1 ? "下一首    " + queuedTitles[1] + "  ·  " + names[1] : "队列中暂无下一首";
        }

        public override void OnVideoReady()
        {
            if (!loading || count == 0) return;
            loading = false;
            ready = true;
            if (awaitingOwner && Networking.IsOwner(gameObject)) StartClock();
            seekSlider.interactable = !awaitingOwner;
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
            displayedSecond = -1;
            commitAt = 0;
            seekSlider.interactable = false;
            deadline = Time.time + 5;
            player.Stop();
        }

        public void Retry()
        {
            if (message != "") { message = ""; Apply(); }
        }

        private void Update()
        {
            if (sliding)
            {
                float phase = Mathf.Clamp01((Time.time-tabStart)/.22f);
                marker.anchoredPosition = new Vector2(Mathf.SmoothStep(tabFrom,tabTo,phase),390);
                sliding = phase < 1;
            }
            if (startedUi && browse.activeSelf && !listing)
            {
                if (editingSearch && Walking()) CancelSearchEdit();
                else if (!editingSearch && onlineInput.isFocused) BeginSearchEdit();
            }
            if (awaiting != "" && Time.time >= searchTimeout)
            {
                awaiting = "";
                status = "搜索超时，请重试";
                Refresh();
            }
            if (immersive && Time.time >= nextMix) Mix();
            if (count == 0 || !startedUi) return;
            if (skipUntil > 0 && Time.time >= skipUntil) ResetSkip();
            if (announceUntil > 0 && Time.time >= announceUntil)
            {
                announceUntil = 0;
                ShowQueueStatus();
            }
            if (commitAt > 0 && Time.time >= commitAt)
            {
                commitAt = 0;
                SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(Seek), generation,
                    Mathf.RoundToInt(seekSlider.value * durations[0] * 1000f));
            }
            int id = tracks[0];
            float target = Position() * .001f;
            if (Networking.IsOwner(gameObject) && !paused && target >= durations[0]) { Advance(); return; }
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
                player.LoadURL(playUrls[id]);
                return;
            }
            if (Time.time < redraw) return;
            redraw = Time.time + .033f;
            float t = player.GetTime();
            if (Time.time >= check && !awaitingOwner)
            {
                check = Time.time + 2;
                if (Mathf.Abs(t - target) > 1.2f)
                {
                    player.SetTime(target);
                    t = target;
                }
            }
            if (now.activeSelf) words.Tick((int)(t * 1000));
            if (commitAt > 0) return;
            ShowProgress(t / durations[0]);
            if (displayedSecond == (int)t) return;
            displayedSecond = (int)t;
            clock.text = Stamp(displayedSecond) + "  /  " + Stamp(durations[0]);
        }

        private string Stamp(int s) { return (s / 60) + ":" + (s % 60 < 10 ? "0" : "") + (s % 60); }
    }
}
