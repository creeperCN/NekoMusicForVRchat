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
        // The world activates this optional panel only when it has an audio analyser.
        public GameObject lightControls, playbackControls;
        public Text lightTitle, rhythmLabel, softnessLabel, brightnessLabel;
        public Slider brightnessSlider;
        [HideInInspector] public bool rhythmEnabled = true, softLights = true;

        public bool IsMusicPlaying()
        {
            return startedUi && count > 0 && ready && !paused && !awaitingOwner && player.IsPlaying;
        }

        public void ToggleLightingPanel()
        {
            bool opening = !lightControls.activeSelf;
            playbackControls.SetActive(!opening);
            lightControls.SetActive(opening);
            RefreshLights();
        }

        public void ToggleRhythm()
        {
            rhythmEnabled = !rhythmEnabled;
            RefreshLights();
        }

        public void ToggleSoftness()
        {
            softLights = !softLights;
            RefreshLights();
        }

        public void RefreshLights()
        {
            if (!Utilities.IsValid(lightControls)) return;
            lightTitle.text = T(lightControls.activeSelf ? "返回" : "灯光");
            rhythmLabel.text = T(rhythmEnabled ? "律动 开" : "律动 关");
            softnessLabel.text = T(softLights ? "柔和" : "动感");
            brightnessLabel.text = T("亮度") + " " + Mathf.RoundToInt(brightnessSlider.value * 100) + "%";
        }
        public Text brand, languageLabel, searchPlaceholder, searchHint, searchLabel, picksLabel, prevLabel, nextLabel, retryLabel;
        // Local UI only. Zero follows the client, 1..6 are manual choices.
        private int preference, locale;
        private string clientLanguage = "zh-CN";
        private string[] languageNames = { "简体中文", "繁體中文", "English", "日本語", "Español", "한국어" };

        public override void OnLanguageChanged(string language)
        {
            clientLanguage = language;
            if (preference == 0) RenderLanguage();
        }

        public void CycleLanguage()
        {
            preference = (preference + 1) % (languageNames.Length + 1);
            RenderLanguage();
        }

        private int ClientLocale()
        {
            if (string.IsNullOrEmpty(clientLanguage)) return 0;
            string code = clientLanguage.ToLowerInvariant().Replace("_","-");
            if (code.StartsWith("zh-hk") || code.StartsWith("zh-tw") || code.StartsWith("zh-hant") || code.StartsWith("zh-mo")) return 1;
            if (code.StartsWith("zh")) return 0;
            if (code.StartsWith("ja")) return 3;
            if (code.StartsWith("es")) return 4;
            if (code.StartsWith("ko")) return 5;
            return 2;
        }

        private void RenderLanguage()
        {
            locale = preference == 0 ? ClientLocale() : preference-1;
            if (!Utilities.IsValid(languageLabel)) return;
            languageLabel.text = (preference == 0 ? "Auto · " : "") + languageNames[locale];
            brand.text = T("岁暮音乐") + "   /   KTV";
            tabs[0].text = T("正在播放");
            tabs[1].text = T("全库搜索");
            searchLabel.text = T("搜索");
            picksLabel.text = T("精选");
            prevLabel.text = T("上一页");
            nextLabel.text = T("下一页");
            retryLabel.text = T("重试");
            RefreshLights();
            searchHint.text = T("点击重置前缀，在末尾输入歌名、歌手、拼音或编号");
            searchPlaceholder.text = T("保留前缀，在末尾输入歌名、歌手或拼音");
            volumeLabel.text = T("音量") + " " + Mathf.RoundToInt(volumeSlider.value * 100) + "%";
            immersionLabel.text = T(immersive ? "沉浸声 开" : "沉浸声 关");
            skipLabel.text = T(skipUntil > Time.time ? (count > 1 ? "确认切歌" : "确认结束") : "切歌");
            words.SetMessages(T("选一首，大家一起听"), T("正在读取歌词…"), T("歌词暂不可用"), T("纯音乐 · 暂无歌词"));
            Refresh();
            RenderTrack();
        }

        private string Localized(string traditional, string english, string japanese, string spanish, string korean)
        {
            if (locale == 1) return traditional;
            if (locale == 3) return japanese;
            if (locale == 4) return spanish;
            if (locale == 5) return korean;
            return english;
        }

        private string T(string key)
        {
            if (locale == 0) return key;
            switch (key)
            {
                case "灯光": return Localized("燈光", "Lights", "照明", "Luces", "조명");
                case "返回": return Localized("返回", "Back", "戻る", "Volver", "돌아가기");
                case "律动 开": return Localized("律動 開", "Beat on", "連動 ON", "Ritmo sí", "연동 켜짐");
                case "律动 关": return Localized("律動 關", "Beat off", "連動 OFF", "Ritmo no", "연동 꺼짐");
                case "柔和": return Localized("柔和", "Soft", "ソフト", "Suave", "부드럽게");
                case "动感": return Localized("動感", "Vivid", "ライブ", "Intenso", "생동감");
                case "亮度": return Localized("亮度", "Level", "明るさ", "Brillo", "밝기");
                case "岁暮音乐": return Localized("歲暮音樂", "Suimu Music", "歳暮音楽", "Suimu Music", "수이무 뮤직");
                case "正在播放": return Localized("正在播放", "Now playing", "再生中", "En curso", "재생 중");
                case "全库搜索": return Localized("全庫搜尋", "Search", "曲を探す", "Buscar", "곡 찾기");
                case "已点": return Localized("已點", "Queue", "予約", "Cola", "예약");
                case "搜索": return Localized("搜尋", "Search", "検索", "Buscar", "검색");
                case "精选": return Localized("精選", "Picks", "おすすめ", "Selección", "추천");
                case "上一页": return Localized("上一頁", "Previous", "前へ", "Anterior", "이전");
                case "下一页": return Localized("下一頁", "Next", "次へ", "Siguiente", "다음");
                case "重试": return Localized("重試", "Retry", "再試行", "Reintentar", "재시도");
                case "点击重置前缀，在末尾输入歌名、歌手、拼音或编号": return Localized("點擊重設前綴，在末尾輸入歌名、歌手、拼音或編號", "Click to reset the prefix. Add a title, artist, pinyin or ID at the end.", "クリックで初期化。末尾に曲名 / 歌手 / ピンイン / 番号を入力", "Haz clic para restaurar el prefijo. Añade título, artista, pinyin o ID al final.", "클릭하면 주소가 초기화됩니다. 끝에 곡명, 가수, 병음 또는 번호를 입력하세요.");
                case "保留前缀，在末尾输入歌名、歌手或拼音": return Localized("保留前綴，在末尾輸入歌名、歌手或拼音", "Keep the prefix and type your search at the end", "先頭のURLを残して末尾に入力", "Conserva el prefijo y escribe al final", "주소를 유지하고 끝에 검색어를 입력하세요");
                case "请使用 KTV 构建工具生成播放地址": return Localized("請使用 KTV 建置工具產生播放網址", "Generate playback URLs with the KTV builder", "KTV ビルダーで再生 URL を生成してください", "Genera las URL con el constructor de KTV", "KTV 빌더에서 재생 주소를 생성하세요");
                case "请在网址末尾输入关键词": return Localized("請在網址末尾輸入關鍵字", "Type at the end of the URL", "URL の末尾に入力してください", "Escribe al final de la URL", "주소 끝에 검색어를 입력하세요");
                case "请稍后再搜": return Localized("請稍後再搜尋", "Wait before searching again", "少し待ってから検索してください", "Espera antes de buscar", "잠시 후 검색하세요");
                case "正在搜索全库…": return Localized("正在搜尋全庫…", "Searching…", "検索中…", "Buscando…", "검색 중…");
                case "请求频繁，请稍后再搜": return Localized("請求過於頻繁，請稍後再試", "Too many requests. Try later.", "しばらくしてから再検索してください", "Demasiadas solicitudes. Espera.", "요청이 많습니다. 잠시 후 다시 시도하세요");
                case "搜索失败，请检查网址权限": return Localized("搜尋失敗，請檢查網址權限", "Search failed. Check URL access.", "検索失敗。URL の許可を確認", "Error. Revisa los permisos de URL.", "검색 실패. URL 권한을 확인하세요");
                case "搜索响应异常": return Localized("搜尋回應異常", "Invalid search response", "検索結果を読み込めません", "Respuesta no válida", "잘못된 검색 응답");
                case "没有匹配的歌曲": return Localized("沒有符合的歌曲", "No songs found", "曲が見つかりません", "Sin resultados", "검색 결과가 없습니다");
                case "队列为空": return Localized("佇列為空", "Queue is empty", "予約はありません", "Cola vacía", "예약곡이 없습니다");
                case "需更新": return Localized("需更新", "Update required", "更新が必要", "Actualizar", "업데이트 필요");
                case "不可播": return Localized("無法播放", "Unavailable", "再生不可", "No disponible", "재생 불가");
                case "播放中": return Localized("播放中", "Playing", "再生中", "En curso", "재생 중");
                case "已加入": return Localized("已加入", "Queued", "予約済み", "En cola", "예약됨");
                case "＋ 点歌": return Localized("＋ 點歌", "+ Add", "＋ 予約", "+ Añadir", "＋ 예약");
                case "{0} 点播": return Localized("{0} 點播", "Requested by {0}", "リクエスト：{0}", "Pedido por {0}", "신청자 {0}");
                case "这首歌已经在队列中": return Localized("這首歌已在佇列中", "Already in the queue", "この曲は予約済みです", "Ya está en la cola", "이미 예약된 곡입니다");
                case "队列已满": return Localized("佇列已滿", "Queue is full", "予約がいっぱいです", "Cola llena", "예약 목록이 가득 찼습니다");
                case "确认切歌": return Localized("確認切歌", "Skip song?", "次の曲へ？", "¿Saltar?", "넘길까요?");
                case "确认结束": return Localized("確認結束", "End song?", "終了する？", "¿Terminar?", "종료할까요?");
                case "切歌": return Localized("切歌", "Skip", "次の曲", "Saltar", "곡 넘기기");
                case "音量": return Localized("音量", "Vol.", "音量", "Vol.", "음량");
                case "沉浸声 开": return Localized("沉浸聲 開", "Stereo on", "立体音 ON", "Estéreo sí", "입체음 켜짐");
                case "沉浸声 关": return Localized("沉浸聲 關", "Stereo off", "立体音 OFF", "Estéreo no", "입체음 꺼짐");
                case "继续": return Localized("繼續", "Resume", "再開", "Reanudar", "계속");
                case "暂停": return Localized("暫停", "Pause", "一時停止", "Pausa", "일시 정지");
                case "二楼  /  KTV": return Localized("二樓  /  KTV", "2F  /  KTV", "2階  /  KTV", "Piso 2  /  KTV", "2층  /  KTV");
                case "等待点歌": return Localized("等待點歌", "Waiting for requests", "リクエスト受付中", "Esperando pedidos", "신청 대기 중");
                case "从曲库选择第一首歌": return Localized("從曲庫選擇第一首歌", "Choose a song to start", "曲を選んでください", "Elige una canción para empezar", "첫 곡을 선택하세요");
                case "正在切换": return Localized("正在切換", "Up now", "切り替え中", "Ahora suena", "곡 전환 중");
                case "下一首": return Localized("下一首", "Up next", "次の曲", "A continuación", "다음 곡");
                case "队列中暂无下一首": return Localized("佇列中暫無下一首", "No songs up next", "次の予約はありません", "No hay más canciones", "다음 예약곡이 없습니다");
                case "无法播放": return Localized("無法播放", "Playback failed", "再生できません", "Error de reproducción", "재생 실패");
                case "检查网址权限或重试": return Localized("檢查網址權限或重試", "Check URL access or retry", "URL の許可を確認して再試行", "Revisa los permisos de URL o reintenta", "URL 권한 확인 또는 재시도");
                case "载入中…": return Localized("載入中…", "Loading…", "読み込み中…", "Cargando…", "불러오는 중…");
                case "载入超时": return Localized("載入逾時", "Loading timed out", "読み込みがタイムアウトしました", "Tiempo de espera agotado", "로딩 시간 초과");
                case "搜索超时，请重试": return Localized("搜尋逾時，請重試", "Search timed out. Retry.", "検索タイムアウト。再試行してください", "Se agotó el tiempo. Reintenta.", "검색 시간 초과. 다시 시도하세요");
                case "选一首，大家一起听": return Localized("選一首，大家一起聽", "Pick a song to share", "みんなで聴く曲を選ぼう", "Elige una canción para todos", "함께 들을 곡을 선택하세요");
                case "正在读取歌词…": return Localized("正在讀取歌詞…", "Loading lyrics…", "歌詞を読み込み中…", "Cargando letra…", "가사 불러오는 중…");
                case "歌词暂不可用": return Localized("歌詞暫時無法使用", "Lyrics unavailable", "歌詞を取得できません", "Letra no disponible", "가사를 불러올 수 없습니다");
                case "纯音乐 · 暂无歌词": return Localized("純音樂 · 暫無歌詞", "Instrumental · No lyrics", "インスト曲 / 歌詞なし", "Instrumental · Sin letra", "연주곡 · 가사 없음");
                default: return key;
            }
        }

        private string RequestedBy(string user)
        {
            return T("{0} 点播").Replace("{0}",user);
        }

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
            clientLanguage = VRCPlayerApi.GetCurrentLanguage();
            RenderLanguage();
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i] == null) names[i] = "";
                if (queuedTitles[i] == null) queuedTitles[i] = "";
                if (queuedArtists[i] == null) queuedArtists[i] = "";
            }
            if (playUrls == null || playUrls.Length == 0)
            {
                state.text = T("请使用 KTV 构建工具生成播放地址");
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
                page.text = T("请在网址末尾输入关键词");
                return;
            }
            if (awaiting == input) return;
            if (Time.time < nextSearch) { page.text = T("请稍后再搜"); return; }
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
            queueLabel.text = T("已点") + "  " + count;
            page.text = n == 0 ? T(listing ? "队列为空" : status) :
                (first / rows.Length + 1) + " / " + ((n + rows.Length - 1) / rows.Length);
            for (int i = 0; i < rows.Length; i++)
            {
                int k = first + i;
                rows[i].transform.parent.gameObject.SetActive(k < n);
                if (k >= n) continue;
                int id = listing ? tracks[k] : matches[k];
                bool enabledRow = listing || available[k];
                rows[i].color = enabledRow ? Color.white : Color.gray;
                string label = !enabledRow ? T(id >= playUrls.Length ? "需更新" : "不可播") : listing ? (k == 0 ? T("播放中") : "" + k) : T(Queued(id) ? "已加入" : "＋ 点歌");
                rows[i].text = label + "     " + (listing ? queuedTitles[k] : resultTitles[k]) + "  /  " + (listing ? queuedArtists[k] : resultArtists[k]) + "     " +
                    Stamp(listing ? durations[k] : lengths[k]) + (listing ? "     " + RequestedBy(names[k]) : "");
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
            if (Queued(id)) { state.text = T("这首歌已经在队列中"); return; }
            if (count >= tracks.Length) { state.text = T("队列已满"); return; }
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
                skipLabel.text = T(count > 1 ? "确认切歌" : "确认结束");
                return;
            }
            ResetSkip();
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(Control), generation, true);
        }

        private void ResetSkip()
        {
            skipUntil = 0;
            skipLabel.text = T("切歌");
        }

        public void AdjustVolume()
        {
            volumeLabel.text = T("音量") + " " + Mathf.RoundToInt(volumeSlider.value * 100) + "%";
            Mix();
        }

        public void ToggleImmersion()
        {
            immersive = !immersive;
            immersionLabel.text = T(immersive ? "沉浸声 开" : "沉浸声 关");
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
            RenderTrack();
            if (count == 0) return;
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

        private void RenderTrack()
        {
            pauseLabel.text = T(paused ? "继续" : "暂停");
            if (count == 0)
            {
                title.text = T("岁暮音乐");
                artist.text = T("二楼  /  KTV");
                byline.text = T("等待点歌");
                state.text = T("从曲库选择第一首歌");
                clock.text = "";
                return;
            }
            title.text = queuedTitles[0];
            artist.text = queuedArtists[0];
            byline.text = RequestedBy(names[0]);
            if (!ready) clock.text = message == "" ? T("载入中…") : "";
            ShowQueueStatus();
        }

        private void ShowQueueStatus()
        {
            if (message != "")
            {
                state.text = (message == "载入超时" ? T(message) : T("无法播放") + "  " + message)
                    + "  ·  " + T("检查网址权限或重试");
                return;
            }
            if (Time.time < announceUntil)
            {
                state.text = T("正在切换") + "    " + queuedTitles[0] + "  ·  " + RequestedBy(names[0]);
                return;
            }
            state.text = count > 1 ? T("下一首") + "    " + queuedTitles[1] + "  ·  " + names[1] : T("队列中暂无下一首");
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
            if (loading || ready) Fail(error.ToString());
        }

        private void Fail(string reason)
        {
            ready = false;
            loading = false;
            message = reason;
            RenderTrack();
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
                if (Networking.IsOwner(gameObject) && !paused && Time.time >= deadline) Advance();
                return;
            }
            if (!ready)
            {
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
