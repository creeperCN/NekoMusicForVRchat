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
        if (UnityEngine.Object.FindObjectsOfType<KtvDeck>().Length != 1)
            throw new Exception("Expected one KTV in scene");
        Preview();
    }

    public static void Preview()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Ktv/Suimu.prefab"));
        var deck = go.GetComponent<KtvDeck>();
        var words = deck.words;
        foreach (var text in go.GetComponentsInChildren<UnityEngine.UI.Text>(true))
            if (!text.font || text.font.name != "MiSans-Medium") throw new Exception("Missing MiSans on " + text.name);
        if (deck.audio.Length == 0 || words.covers.Length != deck.audio.Length ||
            deck.audio.Length != words.details.Length || deck.rows.Length != 5 ||
            UdonSharpEditorUtility.GetBackingUdonBehaviour(deck).SyncMethod != Networking.SyncType.Manual)
            throw new Exception("Invalid KTV wiring");
        var cam = new GameObject("Preview").AddComponent<Camera>();
        cam.transform.position = Vector3.back * 3;
        cam.orthographic = true;
        cam.orthographicSize = .76f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.targetTexture = new RenderTexture(1440,1050,24);

        deck.query.text = "周杰伦";
        deck.Search();
        if (!deck.rows[0].text.Contains("周杰伦")) throw new Exception("Artist filter failed");
        Capture(cam,"library");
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
        deck.progress.fillAmount = .38f;
        deck.clock.text = "01:22  /  03:36";
        Capture(cam,"lyrics");
        Debug.Log("KTV checks passed");
    }

    static void Capture(Camera cam,string name)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = cam.targetTexture;
        var image = new Texture2D(1440,1050,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,1440,1050),0,0);
        Directory.CreateDirectory("../output");
        File.WriteAllBytes("../output/ktv-" + name + ".png", image.EncodeToPNG());
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(image);
    }
}
