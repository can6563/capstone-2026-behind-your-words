using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VisualNovel.Data;

namespace VisualNovel.EditorTools
{
    /// <summary>캐릭터 이미지(스탠딩/프로필/상황)를 자동으로 Sprite로 임포트한다.
    /// 3D 프로젝트 기본 텍스처 타입은 Default라 UI Image(=portrait)에 못 쓴다 → 이 폴더들만 Sprite로.</summary>
    public class CharacterImageImporter : AssetPostprocessor
    {
        static readonly string[] SpriteFolders = { "/케릭터_인게임/", "/케릭터_프로필/", "/케릭터_상황이미지/" };

        void OnPreprocessTexture()
        {
            string p = assetPath.Replace("\\", "/");
            bool want = false;
            foreach (var f in SpriteFolders) if (p.Contains(f)) { want = true; break; }
            if (!want) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            if (ti.maxTextureSize < 4096) ti.maxTextureSize = 4096;
        }
    }

    /// <summary>한 방 셋업: 캐릭터 텍스처를 Sprite로 재임포트 + 투명 스탠딩을 portrait에, 배경을 locationBackground에 배정.</summary>
    public static class CharacterImageTools
    {
        // 투명 스탠딩(배경 제거본) 파일명 → 인물 id
        static readonly Dictionary<string, string> StandingToId = new()
        {
            { "간호사_기본", "C01_SOFIA" },
            { "생태연구원_기본", "C02_ELENA" },
            { "선박엔지니어_기본", "C03_LIAM" },
            { "지도제작자_기본", "C04_MIA" },
            { "소방관_기본", "C05_KAI" },
            { "주최자_기본", "C06_AVA" },
        };

        // 인물 id → 장소 배경 파일 경로
        static readonly Dictionary<string, string> IdToBackground = new()
        {
            { "C01_SOFIA", "Assets/배경/배경_병원.png" },
            { "C02_ELENA", "Assets/배경/배경_숲.jpeg" },
            { "C03_LIAM",  "Assets/배경/배경_선착관리장.png" },
            { "C04_MIA",   "Assets/배경/배경_산.png" },
            { "C05_KAI",   "Assets/배경/배경_벙커.png" },
        };

        const string CutoutDir = "Assets/케릭터_인게임/케릭터_기본_투명";
        const string CharDir = "Assets/VisualNovelData/Characters";

        [MenuItem("Tools/Visual Novel/Setup Character Images")]
        public static void Run()
        {
            // 1) 캐릭터 폴더 텍스처 전부 Sprite로 재임포트(이미 Sprite면 그대로).
            string[] folders = { "Assets/케릭터_인게임", "Assets/케릭터_프로필", "Assets/케릭터_상황이미지" };
            int reimported = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                if (ti.textureType == TextureImporterType.Sprite && ti.maxTextureSize >= 4096) continue;
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                if (ti.maxTextureSize < 4096) ti.maxTextureSize = 4096;
                ti.SaveAndReimport();
                reimported++;
            }

            // 2) 투명 스탠딩 → portrait, 배경 → locationBackground.
            int standing = 0, bg = 0;
            foreach (var kv in StandingToId)
            {
                var prof = LoadProfile(kv.Value);
                if (prof == null) { Debug.LogWarning($"[VN] 프로필 없음: {kv.Value}"); continue; }

                var spr = AssetDatabase.LoadAssetAtPath<Sprite>($"{CutoutDir}/{kv.Key}.png");
                if (spr != null) { prof.standing = spr; standing++; }   // 대화 큰 비주얼(투명). portrait(프로필)는 안 건드림.
                else Debug.LogWarning($"[VN] 투명 스탠딩 없음: {CutoutDir}/{kv.Key}.png");

                if (IdToBackground.TryGetValue(kv.Value, out var bgPath))
                {
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(bgPath);
                    if (tex != null) { prof.locationBackground = tex; bg++; }
                    else Debug.LogWarning($"[VN] 배경 없음: {bgPath}");
                }
                EditorUtility.SetDirty(prof);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[VN] 완료 — Sprite 재임포트 {reimported}장 / 스탠딩 배정 {standing}명 / 배경 배정 {bg}명.");
        }

        static CharacterProfile LoadProfile(string id)
        {
            var hits = AssetDatabase.FindAssets($"{id} t:CharacterProfile", new[] { CharDir });
            if (hits.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<CharacterProfile>(AssetDatabase.GUIDToAssetPath(hits[0]));
        }
    }
}
