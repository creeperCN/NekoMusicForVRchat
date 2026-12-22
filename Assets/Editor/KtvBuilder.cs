// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UdonSharpEditor;
using VRC.SDKBase;
using VRC.SDK3.Video.Components.AVPro;
using VRC.Udon;
using NewYearEve;

public static class KtvBuilder
{
    const string Main = "Assets/Scenes/NewYearEve_Main.unity";
    const string Prefab = "Assets/Ktv/Suimu.prefab";
    const string Gateway = "https://vrc.mxzysoa.com/live/ktv/";
    const int MaxId = 80000;
    const string Origin = "https://music.nekocore.cn";
    const string Root = "岁暮音乐 · KTV";
    [Serializable] class Catalog { public Song[] songs; }
    [Serializable] class Song { public int id, seconds; public string title, artist, media; }
    static Font font;
    static Sprite rounded;
    static UdonBehaviour target;
    static Color White = new Color32(246,245,240,255), Gold = new Color32(255,191,112,255),
        Muted = new Color32(174,180,193,255), Dark = new Color32(15,19,29,255), Tile = new Color32(42,46,58,220);

    public static void Batch()
    {
        KtvCompile.Run();
        EditorSceneManager.OpenScene(Main);
        Build();
        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("KTV installation saved");
    }

    // Expand the table only in the scene copy, ahead of the UdonSharp build step.
    public static void PrepareUrls(KtvDeck deck)
    {
        var words = deck.words;
        deck.playUrls = new VRCUrl[MaxId+1];
        words.details = new VRCUrl[MaxId+1];
        words.covers = new VRCUrl[MaxId+1];
        for (int id = 0; id <= MaxId; id++)
        {
            deck.playUrls[id] = new VRCUrl(Gateway + "play/" + id + ".mp3");
            words.details[id] = new VRCUrl(Origin + "/api/music/info/" + id);
            words.covers[id] = new VRCUrl(Origin + "/api/music/cover/" + id);
        }
        UdonSharpEditorUtility.CopyProxyToUdon(words);
        UdonSharpEditorUtility.CopyProxyToUdon(deck);
    }

    [MenuItem("New Year Eve/KTV/Rebuild music screen")]
    public static void Build()
    {
        var screen = GameObject.Find("KTV screen");

        var songs = JsonUtility.FromJson<Catalog>(System.IO.File.ReadAllText("Assets/Ktv/catalog.json")).songs;
        if (songs.Length == 0 || songs.Any(s => s.id < 1 || s.id > MaxId || s.seconds <= 0 ||
            !System.Text.RegularExpressions.Regex.IsMatch(s.media, "^/media/music/" + s.id + "/[a-zA-Z0-9_-]+[.]mp3$")))
            throw new Exception("Invalid KTV catalog");
        font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Ktv/MiSans-Medium.ttf");
        rounded = CornerSprite();
        if (!font || !rounded) throw new Exception("Missing KTV resources. Install the original MiSans-Medium.ttf in Assets/Ktv before building.");
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var old = scene.GetRootGameObjects().FirstOrDefault(go =>
            PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go) == Prefab);
        var detached = scene.GetRootGameObjects().SingleOrDefault(go =>
            go != old && go.name == Root && go.GetComponent<KtvDeck>());
        var root = new GameObject(Root);
        var player = root.AddComponent<VRCAVProVideoPlayer>();
        var video = new SerializedObject(player);
        video.FindProperty("loop").boolValue = false;
        video.FindProperty("autoPlay").boolValue = false;
        video.ApplyModifiedPropertiesWithoutUndo();
        var deck = root.AddUdonSharpComponent<KtvDeck>();
        var visual = new GameObject("Lyrics");
        visual.transform.SetParent(root.transform, false);
        var words = visual.AddUdonSharpComponent<KtvWords>();
        target = UdonSharpEditorUtility.GetBackingUdonBehaviour(deck);
        target.SyncMethod = Networking.SyncType.Manual;
        UdonSharpEditorUtility.GetBackingUdonBehaviour(words).SyncMethod = Networking.SyncType.None;
        deck.words = words;
        deck.player = player;
        deck.titles = songs.Select(s => s.title).ToArray();
        deck.artists = songs.Select(s => s.artist).ToArray();
        deck.songIds = songs.Select(s => s.id).ToArray();
        deck.seconds = songs.Select(s => s.seconds).ToArray();
        // Udon cannot construct VRCUrls dynamically. All rooms share immutable
        // ID-based addresses, without storing track metadata or search results here.
        deck.prefix = new VRCUrl(Gateway + "search?q=");
        deck.playUrls = words.details = words.covers = new VRCUrl[0];
        var sound = new GameObject("Room speaker");
        sound.transform.SetParent(root.transform, false);
        deck.speaker = sound.AddComponent<AudioSource>();
        deck.speaker.playOnAwake = false;
        deck.speaker.volume = .55f;
        deck.speaker.spatialBlend = 1;
        deck.speaker.rolloffMode = AudioRolloffMode.Linear;
        deck.speaker.minDistance = 2;
        deck.speaker.maxDistance = 7;
        deck.speaker.dopplerLevel = 0;
        var speaker = new SerializedObject(sound.AddComponent<VRCAVProVideoSpeaker>());
        speaker.FindProperty("videoPlayer").objectReferenceValue = player;
        speaker.FindProperty("mode").enumValueIndex = (int)VRCAVProVideoSpeaker.ChannelMode.StereoMix;
        speaker.ApplyModifiedPropertiesWithoutUndo();

        var ui = Rect(root.transform,"KTV",0,0,1600,900); // 16:9 world screen
        ui.localScale = Vector3.one * .0018f;
        ui.gameObject.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        ui.gameObject.AddComponent<GraphicRaycaster>();
        var box = ui.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(1600,900,2);
        ui.gameObject.AddComponent<VRC.SDK3.Components.VRCUiShape>();
        words.ambient = Rect(ui,"Backdrop",0,0,1600,900).gameObject.AddComponent<RawImage>();
        words.ambient.raycastTarget = false;
        // Opaque, baked gradient independent of the downloaded cover.
        words.ambient.material = null;
        words.ambient.texture = Backdrop();
        words.ambient.color = Color.white;
        for(int i=0;i<5;i++)
            Panel(ui,"Wave "+i,-648+i*11,450,6,new[]{15,33,48,26,18}[i],Gold);
        deck.brand = Label(ui,"岁暮音乐   /   KTV",-410,451,368,58,38,White,TextAnchor.MiddleLeft);
        deck.languageLabel = Button(ui,"自动","CycleLanguage",-76,449,244);
        var playing = Button(ui,"正在播放","ShowNow",162,449,192);
        var library = Button(ui,"全库搜索","OpenLibrary",372,449,192);
        deck.queueLabel = Button(ui,"已点  0","ListQueue",582,449,192);
        deck.tabs = new[] { playing, library, deck.queueLabel };
        Panel(ui,"Rule",0,390,1304,2,new Color(1,1,1,.09f));
        deck.marker = Panel(ui,"Selected",162,390,84,5,Gold).rectTransform;
        var now = Rect(ui,"Now",0,48,1360,630);
        deck.now = now.gameObject;
        Panel(now,"Shadow",-437,76,424,424,new Color(0,0,0,.35f));
        var album = Panel(now,"Record",-437,85,412,412,new Color32(49,39,43,255));
        album.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        for(int i=0;i<31;i++)
            Panel(album.transform,"Groove "+i,(i-15)*10,35,5,14+Mathf.Abs(Mathf.Cos(i*.73f))*116*Mathf.Sin(i*Mathf.PI/30),Gold);
        Label(album.transform,"S U I M U    /    M U S I C",0,-91,390,56,23,White);
        words.art = Rect(album.transform,"Cover",0,0,412,412).gameObject.AddComponent<RawImage>();
        words.art.raycastTarget = false;
        words.art.enabled = false;
        deck.title = Label(now,"岁暮音乐",-437,-175,442,64,44,White);
        deck.artist = Label(now,"二楼  /  KTV",-437,-239,442,48,30,Muted);
        deck.byline = Label(now,"等待点歌",-437,-294,442,44,26,Gold);

        var region = Rect(now,"Verse",-122,0,0,0);
        var near = SoftText("Near",.9f);
        var far = SoftText("Far",1.48f);
        words.lines = new Text[5];
        for (int i=0;i<5;i++)
        {
            int d = Math.Abs(i-2);
            var line = Left(region,"Line " + i,(2-i)*98,d == 0 ? 46 : 38,
                d == 2 ? new Color32(175,180,193,82) : d == 1 ? new Color32(195,200,212,164) : new Color32(143,146,156,255));
            if(d>0) line.material = d==1 ? near : far;
            words.lines[i] = line;
        }
        words.clip = Rect(region,"Sweep",0,0,0,68);
        words.clip.pivot = new Vector2(0,.5f);
        words.clip.gameObject.AddComponent<RectMask2D>();
        words.lit = Left(words.clip,"Karaoke",0,46,White);
        words.lit.rectTransform.anchorMin = words.lit.rectTransform.anchorMax = new Vector2(0,.5f);
        words.measure = Left(region,"Measure",0,46,Color.clear);
        words.measure.resizeTextForBestFit = false;
        words.measure.horizontalOverflow = HorizontalWrapMode.Overflow;

        var browser = Rect(ui,"Library",0,45,1350,660);
        deck.browse = browser.gameObject;
        var input = Panel(browser,"Search",-113,286,1080,80,Tile);
        input.raycastTarget = true;
        deck.onlineInput = input.gameObject.AddComponent<VRC.SDK3.Components.VRCUrlInputField>();
        deck.onlineInput.targetGraphic = input;
        deck.onlineInput.characterLimit = 140;
        deck.onlineInput.lineType = VRC.SDK3.Components.VRCUrlInputField.LineType.SingleLine;
        deck.onlineInput.contentType = VRC.SDK3.Components.VRCUrlInputField.ContentType.Standard;
        deck.onlineInput.textComponent = Label(input.transform,"",0,0,1010,68,25,White,TextAnchor.MiddleLeft);
        deck.searchPlaceholder = Label(input.transform,"保留前缀，在末尾输入歌名、歌手或拼音",0,0,1010,68,31,Muted,TextAnchor.MiddleLeft);
        deck.onlineInput.placeholder = deck.searchPlaceholder;
        deck.onlineInput.navigation = new Navigation { mode = Navigation.Mode.None };
        var trigger = input.gameObject.AddComponent<EventTrigger>();
        var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
        UnityEventTools.AddStringPersistentListener(click.callback,target.SendCustomEvent,"BeginSearchEdit");
        trigger.triggers.Add(click);
        UnityEventTools.AddStringPersistentListener(deck.onlineInput.onEndEdit,target.SendCustomEvent,"EndSearchEdit");
        deck.searchLabel = Button(browser,"搜索","Search",551,286,201,true);
        deck.picksLabel = Button(browser,"精选","Picks",-576,-302,146);
        deck.searchHint = Label(browser,"点击重置前缀，在末尾输入歌名、歌手、拼音或编号",-113,224,1050,38,23,Muted,TextAnchor.MiddleLeft);
        deck.rows = new Text[5];
        for (int i=0;i<5;i++)
        {
            var row = Button(browser,"","Row"+i,0,164-i*94,1304);
            row.alignment = TextAnchor.MiddleLeft;
            deck.rows[i] = row;
        }
        deck.prevLabel = Button(browser,"上一页","Previous",-364,-302,210);
        deck.page = Label(browser,"",0,-302,480,54,28,Muted);
        deck.nextLabel = Button(browser,"下一页","More",364,-302,210);
        deck.browse.SetActive(false);
        deck.now.SetActive(true);

        deck.state = Label(ui,"从曲库选择第一首歌",-165,-322,960,46,26,Muted,TextAnchor.MiddleLeft);
        deck.clock = Label(ui,"",490,-322,316,46,27,White,TextAnchor.MiddleRight);
        deck.seekSlider = Bar(ui,"Scrub",0,-355,1300,0);
        deck.seekSlider.interactable = false;
        var controls = Rect(ui,"Playback",0,-416,1320,76);
        deck.playbackControls = controls.gameObject;
        deck.volumeLabel = Label(controls,"音量 55%",-590,0,134,52,26,White);
        deck.volumeSlider = Bar(controls,"AdjustVolume",-416,0,182,deck.speaker.volume);
        deck.immersionLabel = Button(controls,"沉浸声 关","ToggleImmersion",-204,0,188);
        deck.pauseLabel = Button(controls,"暂停","Toggle",0,0,180,true);
        deck.skipLabel = Button(controls,"切歌","Skip",194,0,168);
        deck.retryLabel = Button(controls,"重试","Retry",379,0,162);
        deck.lightTitle = Button(ui,"灯光","ToggleLightingPanel",566,-416,170);
        deck.lightTitle.transform.parent.gameObject.SetActive(false);
        var lights = Rect(ui,"Room lighting",0,-416,1320,76);
        deck.lightControls = lights.gameObject;
        deck.brightnessLabel = Label(lights,"亮度 65%",-578,0,160,54,26,Gold);
        deck.brightnessSlider = Bar(lights,"RefreshLights",-270,0,394,.65f);
        deck.rhythmLabel = Button(lights,"律动 开","ToggleRhythm",75,0,228);
        deck.softnessLabel = Button(lights,"柔和","ToggleSoftness",335,0,248);
        deck.lightControls.SetActive(false);
        Label(ui,"本程序接入 Neko歌姬计划 API，API 技术来源：Neko歌姬计划   ·   使用 MiSans 字体",0,-470,1370,30,18,Muted);
        Label(ui,"https://github.com/FantasyNetworkCN/NekoMusicDocs      ·      https://github.com/creeperCN/NekoMusicForVRchat",0,-498,1370,28,18,Muted);

        // 16:9 screen: the original 1440x1050 composition is kept intact inside a uniform
        // 900/1050-scaled Content wrapper centred on the 1600x900 canvas (no stretched fonts).
        var content = Rect(ui,"Content",0,0,1440,1050);
        content.localScale = new Vector3(900f/1050f,900f/1050f,1f);
        foreach(var ch in ui.Cast<Transform>().ToArray())
            if(ch!=content && ch.name!="Backdrop") ch.SetParent(content,false);
        // VRC Ui Shape requirement: the Canvas and all its children must NOT be on the UI layer.
        // The UI layer makes the canvas render but prevents VRChat's pointer from clicking buttons.
        foreach(var t in ui.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
        UdonSharpEditorUtility.CopyProxyToUdon(words);
        UdonSharpEditorUtility.CopyProxyToUdon(deck);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        UnityEngine.Object.DestroyImmediate(root);
        if (!prefab) throw new Exception("KTV prefab save failed");
        var installed = old ? old : (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        installed.name = Root;
        if (detached)
        {
            // Migrate the unpacked screen without changing its room placement or network IDs.
            installed.transform.SetPositionAndRotation(detached.transform.position,detached.transform.rotation);
            foreach (var descriptor in UnityEngine.Object.FindObjectsOfType<VRC_SceneDescriptor>())
            {
                var data = new SerializedObject(descriptor);
                var ids = data.FindProperty("NetworkIDs");
                for (int i=0;i<ids.arraySize;i++)
                {
                    var obj = ids.GetArrayElementAtIndex(i).FindPropertyRelative("gameObject");
                    if (obj.objectReferenceValue == detached) obj.objectReferenceValue = installed;
                    else if (obj.objectReferenceValue == detached.GetComponent<KtvDeck>().words.gameObject)
                        obj.objectReferenceValue = installed.GetComponent<KtvDeck>().words.gameObject;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            UnityEngine.Object.DestroyImmediate(detached);
        }
        else if (screen) installed.transform.SetPositionAndRotation(screen.transform.position + Vector3.left * .215f,Quaternion.Euler(0,90,0)); // +0.10m clearance for world-space canvas
        else if (!old) installed.transform.position = new Vector3(0,1.5f,0);
        PrefabUtility.RecordPrefabInstancePropertyModifications(installed.transform);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // Generate the nine-sliced UI corner in Unity so a separate art pack is unnecessary.
    static Material SoftText(string name,float radius)
    {
        string path = "Assets/Ktv/Lyric"+name+".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m) {
            m = new Material(Shader.Find("Suimu/Soft Lyrics"));
            AssetDatabase.CreateAsset(m,path);
        }
        m.SetFloat("_Radius",radius);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Backdrop()
    {
        const string path = "Assets/Ktv/Dusk.asset";
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if(!t) {
            t = new Texture2D(128,72,TextureFormat.RGBA32,false);
            AssetDatabase.CreateAsset(t,path);
        }
        for(int y=0;y<72;y++) for(int x=0;x<128;x++) {
            var p = new Vector2(x,y);
            float warm = Mathf.Exp(-(p-new Vector2(34,62)).sqrMagnitude/1150f);
            float cool = Mathf.Exp(-(p-new Vector2(103,33)).sqrMagnitude/1600f);
            t.SetPixel(x,y,new Color(.035f+.17f*warm+.02f*cool,.045f+.083f*warm+.055f*cool,.063f+.07f*warm+.09f*cool));
        }
        t.wrapMode = TextureWrapMode.Clamp;
        t.Apply();
        EditorUtility.SetDirty(t);
        AssetDatabase.SaveAssets();
        return t;
    }

    static Sprite CornerSprite()
    {
        const string path = "Assets/Ktv/Corner.png";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing) return existing;
        var tex = new Texture2D(64,64,TextureFormat.RGBA32,false);
        for (int y=0;y<64;y++)
        for (int x=0;x<64;x++)
        {
            var d = new Vector2(Mathf.Max(0,Mathf.Abs(x-31.5f)-10),Mathf.Max(0,Mathf.Abs(y-31.5f)-10));
            tex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(22.5f-d.magnitude)));
        }
        System.IO.File.WriteAllBytes(path,tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spriteBorder = new Vector4(23,23,23,23);
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static RectTransform Rect(Transform parent,string name,float x,float y,float w,float h)
    {
        var r = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        r.gameObject.layer = 5;
        r.SetParent(parent,false);
        r.sizeDelta = new Vector2(w,h);
        r.anchoredPosition = new Vector2(x,y);
        return r;
    }

    static Image Panel(Transform parent,string name,float x,float y,float w,float h,Color color)
    {
        var panel = Rect(parent,name,x,y,w,h).gameObject.AddComponent<Image>();
        panel.sprite = rounded;
        panel.type = Image.Type.Sliced;
        panel.color = color;
        panel.raycastTarget = false;
        return panel;
    }

    static Text Left(Transform parent,string name,float y,int size,Color color)
    {
        var t = Label(parent,"",0,y,760,68,size,color,TextAnchor.MiddleLeft);
        t.name = name;
        t.rectTransform.pivot = new Vector2(0,.5f);
        return t;
    }

    static Text Label(Transform parent,string value,float x,float y,float w,float h,int size,Color color,TextAnchor align=TextAnchor.MiddleCenter)
    {
        var t = Rect(parent,"Label",x,y,w,h).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.supportRichText = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.resizeTextForBestFit = true;
        t.resizeTextMinSize = 16;
        t.resizeTextMaxSize = size;
        t.text = value;
        t.raycastTarget = false;
        return t;
    }

    static Slider Bar(Transform parent,string action,float x,float y,float width,float initial)
    {
        var hit = Panel(parent,action,x,y,width+30,44,Color.clear);
        hit.raycastTarget = true;
        var rail = Panel(hit.transform,"Rail",0,0,width,7,new Color32(70,83,96,255));
        rail.sprite = null;
        var fill = Panel(rail.transform,"Fill",0,0,0,0,Gold);
        fill.sprite = null;
        var knob = Panel(rail.transform,"Handle",0,0,22,22,White);
        var bar = hit.gameObject.AddComponent<Slider>();
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        bar.fillRect = fill.rectTransform;
        bar.handleRect = knob.rectTransform;
        bar.targetGraphic = knob;
        bar.value = initial;
        UnityEventTools.AddStringPersistentListener(bar.onValueChanged,target.SendCustomEvent,action);
        return bar;
    }

    static Text Button(Transform parent,string text,string action,float x,float y,float width,bool accent=false)
    {
        var bg = Panel(parent,action,x,y,width,76,accent ? Gold : Tile);
        bg.raycastTarget = true;
        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        var colors = btn.colors;
        colors.normalColor = new Color(.8f,.8f,.8f,1);
        colors.highlightedColor = Color.white;
        colors.selectedColor = colors.normalColor;
        colors.pressedColor = new Color(.68f,.55f,.43f,1);
        colors.fadeDuration = .11f;
        btn.colors = colors;
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        UnityEventTools.AddStringPersistentListener(btn.onClick,target.SendCustomEvent,action);
        return Label(bg.transform,text,0,0,width-44,60,31,accent ? Dark : White);
    }
}

public sealed class KtvSceneProcessor : UnityEditor.Build.IProcessSceneWithReport
{
    public int callbackOrder => -100;
    public void OnProcessScene(UnityEngine.SceneManagement.Scene scene, UnityEditor.Build.Reporting.BuildReport report)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var deck in root.GetComponentsInChildren<KtvDeck>(true))
                KtvBuilder.PrepareUrls(deck);
    }
}
