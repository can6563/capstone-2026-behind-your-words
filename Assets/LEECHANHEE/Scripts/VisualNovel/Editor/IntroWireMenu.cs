using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VisualNovel.Data;

namespace VisualNovel.EditorTools
{
    /// <summary>
    /// GameConfig.roster의 각 인물에, characterId가 일치하는 DialogueScript(C0X_*_Intro)를
    /// introScript 슬롯에 자동 연결한다. 인트로가 'npc마다 확실하게' 재생되도록 보장하는 도구.
    /// 이미 연결된 항목은 건드리지 않으며, 여러 번 눌러도 안전(idempotent).
    /// Tools ▸ Visual Novel ▸ Auto-wire Intro Scripts
    /// </summary>
    public static class IntroWireMenu
    {
        [MenuItem("Tools/Visual Novel/Auto-wire Intro Scripts")]
        public static void WireIntros()
        {
            // characterId → DialogueScript 매핑.
            var byId = new Dictionary<string, DialogueScript>();
            foreach (var guid in AssetDatabase.FindAssets("t:DialogueScript"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var ds = AssetDatabase.LoadAssetAtPath<DialogueScript>(path);
                if (ds != null && !string.IsNullOrEmpty(ds.characterId)) byId[ds.characterId] = ds;
            }

            int wired = 0, already = 0, missing = 0;
            var report = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:GameConfig"))
            {
                var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>(AssetDatabase.GUIDToAssetPath(guid));
                if (cfg == null || cfg.roster == null) continue;
                bool changed = false;
                foreach (var e in cfg.roster)
                {
                    if (e?.profile == null || string.IsNullOrEmpty(e.profile.characterId)) continue;
                    if (e.introScript != null) { already++; continue; }
                    if (byId.TryGetValue(e.profile.characterId, out var ds))
                    {
                        e.introScript = ds;
                        changed = true; wired++;
                        report.Add($"  ✔ {e.profile.characterId} → {ds.name}");
                    }
                    else { missing++; report.Add($"  ✘ {e.profile.characterId} : 일치하는 Intro 스크립트 없음"); }
                }
                if (changed) EditorUtility.SetDirty(cfg);
            }
            AssetDatabase.SaveAssets();

            Debug.Log($"[VisualNovel] 인트로 자동 연결 완료 — 새로 연결 {wired} / 이미 연결 {already} / 없음 {missing}\n"
                      + string.Join("\n", report));
        }
    }
}
