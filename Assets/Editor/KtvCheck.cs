// SPDX-License-Identifier: AGPL-3.0-only
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using NewYearEve;
using UdonSharpEditor;
using VRC.SDKBase;

public static class KtvCheck
{
    public static void Run()
    {
        KtvBuilder.Batch();
        VerifyInstalled();
    }

    public static void VerifyInstalled()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/NewYearEve_Main.unity");
        var installed = UnityEngine.Object.FindObjectsOfType<KtvDeck>();
        if (installed.Length != 1 || !installed[0].seekSlider || !installed[0].volumeSlider ||
            !installed[0].skipLabel || !installed[0].immersionLabel || !installed[0].words)
            throw new Exception("Expected one KTV in scene");
        Preview();
    }

    public static void Preview()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ktv/Suimu.prefab"));
        var deck = go.GetComponent<KtvDeck>();
        new KtvSceneProcessor().OnProcessScene(go.scene, null);
        var words = deck.words;
        var backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(deck);
        if (!backing.publicVariables.TryGetVariableValue("onlineInput", out VRC.SDK3.Components.VRCUrlInputField input)
            || input != deck.onlineInput || !input ||
            !backing.publicVariables.TryGetVariableValue("playUrls", out VRCUrl[] pool) || pool.Length != 80001)
            throw new Exception("Missing Udon search bindings");
        foreach (var text in go.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            if (!text.font || text.font.name != "MiSans-Medium") throw new Exception("Missing MiSans on " + text.name);
        if (deck.playUrls.Length == 0 || words.covers.Length != deck.playUrls.Length ||
            deck.playUrls.Length != words.details.Length || deck.rows.Length != 5 ||
            UdonSharpEditorUtility.GetBackingUdonBehaviour(deck).SyncMethod != Networking.SyncType.Manual)
            throw new Exception("Invalid KTV wiring");
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
            if (t.gameObject.layer == 5) throw new Exception("KTV pointer blocked on " + t.name);
        foreach (var bar in new[] { deck.seekSlider, deck.volumeSlider, deck.brightnessSlider })
            if (!bar || !bar.fillRect || !bar.handleRect || bar.onValueChanged.GetPersistentTarget(0) != backing ||
                !bar.GetComponent<UnityEngine.UI.Image>().raycastTarget) throw new Exception("Broken slider");
        var events = new GameObject("Pointer").AddComponent<UnityEngine.EventSystems.EventSystem>();
        if (deck.lightControls.activeSelf) throw new Exception("Lighting controls require a room binding");
        deck.lightTitle.transform.parent.gameObject.SetActive(true);
        deck.ToggleLightingPanel();
        if (deck.playbackControls.activeSelf || !deck.lightControls.activeSelf) throw new Exception("Lighting panel failed");
        TestDrag(deck.brightnessSlider,events,.4f);
        deck.ToggleRhythm();
        deck.ToggleSoftness();
        if (deck.rhythmEnabled || deck.softLights || deck.brightnessLabel.text!="亮度 40%")
            throw new Exception("Lighting controls failed");
        deck.brightnessSlider.value=.65f;
        deck.ToggleRhythm();
        deck.ToggleSoftness();
        deck.ToggleLightingPanel();
        if (!deck.playbackControls.activeSelf || deck.lightControls.activeSelf) throw new Exception("Playback controls missing");
        deck.seekSlider.interactable = true;
        TestDrag(deck.seekSlider,events,.75f);
        TestDrag(deck.seekSlider,events,.1f);
        deck.seekSlider.value = 0;
        deck.seekSlider.interactable = false;
        TestDrag(deck.volumeSlider,events,.27f);
        deck.AdjustVolume();
        if (!Mathf.Approximately(deck.speaker.volume,.27f)) throw new Exception("Volume failed");
        deck.ToggleImmersion();
        if (deck.speaker.spatialBlend != 0) throw new Exception("Stereo failed");
        deck.ToggleImmersion();
        deck.volumeSlider.value = .55f;
        deck.AdjustVolume();
        var cam = new GameObject("Preview").AddComponent<Camera>();
        cam.transform.position = Vector3.back * 3;
        cam.orthographic = true;
        cam.orthographicSize = .81f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.targetTexture = new RenderTexture(1600,900,24);

        deck.OpenLibrary();
        var trigger = input.GetComponent<UnityEngine.EventSystems.EventTrigger>();
        if (!trigger || trigger.triggers.Count != 1 ||
            trigger.triggers[0].eventID != UnityEngine.EventSystems.EventTriggerType.PointerDown ||
            trigger.triggers[0].callback.GetPersistentTarget(0) != backing ||
            input.onEndEdit.GetPersistentTarget(0) != backing)
            throw new Exception("Search focus events missing");
        var movement = typeof(KtvDeck).GetMethod("HasMoved",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        bool Moved(Vector3 delta, Vector3 speed) => (bool)movement.Invoke(deck,new object[] { delta, speed });
        if (!Moved(Vector3.zero, Vector3.forward) || !Moved(Vector3.left * .2f, Vector3.zero) ||
            Moved(Vector3.right * .01f, Vector3.up)) throw new Exception("Search movement guard failed");
        foreach (var damaged in new[] { "https://vrc.mx", deck.prefix.Get() + "wasd", "" })
        {
            input.SetUrl(new VRCUrl(damaged));
            deck.BeginSearchEdit();
            if (input.GetUrl().Get() != deck.prefix.Get()) throw new Exception("Search reset failed");
        }
        input.SetUrl(new VRCUrl(deck.prefix.Get() + "wasd"));
        deck.ShowNow();
        if (input.GetUrl().Get() != deck.prefix.Get()) throw new Exception("Search cancellation failed");
        deck.OpenLibrary();
        deck.ParseResults("{\"results\":[{\"id\":59637,\"title\":\"淋一场雨\",\"artist\":\"LBI利比（时柏尘）\",\"seconds\":201,\"playable\":true},{\"id\":12,\"title\":\"不可播放测试\",\"artist\":\"测试\",\"seconds\":135,\"playable\":false}]}");
        if (!deck.rows[0].text.Contains("淋一场雨") || !deck.rows[1].text.Contains("不可播") ||
            !deck.playUrls[59637].Get().EndsWith("/play/59637.mp3") || !words.details[59637].Get().EndsWith("/info/59637"))
            throw new Exception("Online search mapping failed");
        Capture(cam,"library");
        var languageButton = deck.languageLabel.GetComponentInParent<UnityEngine.UI.Button>();
        if (!languageButton || languageButton.onClick.GetPersistentTarget(0) != backing)
            throw new Exception("Language button missing");
        string[] codes = { "zh-CN", "zh-HK", "en-US", "ja", "es-ES", "ko" };
        string[] labels = { "搜索", "搜尋", "Search", "検索", "Buscar", "검색" };
        for (int i=0;i<codes.Length;i++)
        {
            deck.OnLanguageChanged(codes[i]);
            if (i>=2 && deck.lightTitle.text=="灯光") throw new Exception("Lighting translation missing");
            if (deck.searchLabel.text != labels[i] || !deck.rows[0].text.Contains("淋一场雨") ||
                input.GetUrl().Get() != deck.prefix.Get()) throw new Exception("Locale failed: "+codes[i]);
            if (i>=2) Capture(cam,"library-"+codes[i]);
        }
        deck.CycleLanguage();
        deck.OnLanguageChanged("ja");
        if (deck.searchLabel.text != "搜索") throw new Exception("Manual override lost");
        for(int i=1;i<codes.Length;i++)
        {
            deck.CycleLanguage();
            if(deck.searchLabel.text != labels[i]) throw new Exception("Manual locale failed: "+codes[i]);
        }
        deck.CycleLanguage();
        if(deck.searchLabel.text!="検索") throw new Exception("Auto language not restored");
        deck.OnLanguageChanged("zh-CN");
        if (!deck.marker || deck.tabs.Length != 3 || deck.marker.anchoredPosition.x != 372 ||
            words.lines[0].material.shader.name != "Suimu/Soft Lyrics" ||
            words.lines[2].material == words.lines[0].material)
            throw new Exception("Broken KTV tabs or lyric material");
        const string sample = "{\"id\":5,\"title\":\"测试\",\"artist\":\"歌手\",\"seconds\":20,\"playable\":true}";
        deck.ParseResults("{\"results\":[" + string.Join(",",new[]{ sample,sample,sample,sample,sample,
            sample.Replace("20,", "86401,") }) + "]}");
        deck.More();
        deck.ListQueue();
        deck.BeginSearchEdit();
        if (!deck.rows[0].text.Contains("不可播") || deck.page.text != "2 / 2" ||
            deck.marker.anchoredPosition.x != 372 || input.GetUrl().Get() != deck.prefix.Get())
            throw new Exception("Search page restore or duration validation failed");
        deck.ShowNow();
        words.Parse("{\"data\":{\"lyrics\":\"[00:01.50]甲\\n[00:03.00]乙\"}}");
        words.Tick(3200);
        if (words.lines[2].text != "乙") throw new Exception("LRC timing failed");
        words.Tick(1500);
        if (words.lines[2].text != "甲") throw new Exception("Backward seek failed");
        words.Parse("{\"data\":{\"lyricsRich\":{\"lines\":[{\"startMs\":0,\"text\":\"屋檐挂上红灯笼\"},{\"startMs\":1500,\"text\":\"炉火照亮归来的路\"},{\"startMs\":3000,\"text\":\"我们一起等新年\",\"words\":[{\"text\":\"我们一起\",\"startMs\":3000,\"endMs\":4000},{\"text\":\"等新年\",\"startMs\":4000,\"endMs\":6000}]},{\"startMs\":6000,\"text\":\"窗外飘起了小雪\"},{\"startMs\":8000,\"text\":\"茶也刚刚好\"}]}}}");
        words.Tick(3500);
        float half = words.clip.sizeDelta.x;
        words.Tick(4100);
        if (half <= 0 || words.clip.sizeDelta.x <= half) throw new Exception("Word sweep failed");
        deck.title.text = "等新年";
        deck.artist.text = "歌词同步测试";
        deck.byline.text = "MAX  点播";
        deck.state.text = "下一首    拜新年";
        deck.seekSlider.interactable = true;
        deck.seekSlider.value = .38f;
        deck.clock.text = "01:22  /  03:36";
        Capture(cam,"lyrics");
        deck.ToggleLightingPanel();
        Capture(cam,"lights");
        deck.ToggleLightingPanel();
        float beforeSwitch = words.clip.sizeDelta.x;
        deck.OnLanguageChanged("es");
        if (words.clip.sizeDelta.x != beforeSwitch || words.lit.text != "我们一起等新年")
            throw new Exception("Language change disturbed active lyrics");
        deck.OnLanguageChanged("zh-CN");
        words.Tick(3500);
        if (Mathf.Abs(words.clip.sizeDelta.x-half) > .01f) throw new Exception("Word rewind failed");
        words.Parse("{\"data\":{\"lyricsRich\":{\"lines\":[{\"startMs\":0,\"text\":\"甲\",\"words\":[{}]}]}}}");
        words.Tick(100);
        if (words.clip.sizeDelta.x != 760 || words.lit.text != "甲") throw new Exception("Line fallback failed");
        words.Parse("{}");
        if (words.lit.text != "" || words.lines[1].text != "" || words.clip.sizeDelta.x != 0)
            throw new Exception("Stale lyric after song change");
        // Release the 240k test URLs before Unity serializes the temporary scene on close.
        deck.playUrls = new VRCUrl[0];
        words.covers = new VRCUrl[0];
        words.details = new VRCUrl[0];
        UdonSharpEditorUtility.CopyProxyToUdon(deck);
        UdonSharpEditorUtility.CopyProxyToUdon(words);
        Debug.Log("KTV checks passed");
    }

    static void TestDrag(UnityEngine.UI.Slider bar, UnityEngine.EventSystems.EventSystem events, float fraction)
    {
        Canvas.ForceUpdateCanvases();
        var rail = (RectTransform)bar.handleRect.parent;
        var pointer = new UnityEngine.EventSystems.PointerEventData(events);
        pointer.position = rail.TransformPoint(new Vector3(rail.rect.xMin + rail.rect.width * fraction,0,0));
        bar.OnDrag(pointer);
        if (Mathf.Abs(bar.value - fraction) > .001f) throw new Exception("Drag failed on " + bar.name);
    }

    static void Capture(Camera cam,string name)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = cam.targetTexture;
        var image = new Texture2D(1600,900,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1600,900),0,0);
        Directory.CreateDirectory("../output");
        File.WriteAllBytes("../output/ktv-" + name + ".png", image.EncodeToPNG());
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(image);
    }
}
