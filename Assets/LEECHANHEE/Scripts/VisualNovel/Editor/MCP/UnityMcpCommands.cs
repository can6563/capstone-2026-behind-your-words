using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace VisualNovel.EditorTools.Mcp
{
    /// <summary>Executes one bridge command on the main thread and returns a JSON-friendly result.</summary>
    public static class UnityMcpCommands
    {
        public static JToken Execute(string command, JObject p, Func<int, string, JArray> getLogs)
        {
            switch (command)
            {
                case "ping":                  return new JObject { ["pong"] = true, ["unity"] = Application.unityVersion };
                case "get_hierarchy":         return GetHierarchy(p);
                case "find":                  return Find(p);
                case "create_gameobject":     return CreateGameObject(p);
                case "delete_gameobject":     return DeleteGameObject(p);
                case "set_transform":         return SetTransform(p);
                case "add_component":         return AddComponent(p);
                case "get_components":        return GetComponents(p);
                case "set_component_property":return SetComponentProperty(p);
                case "get_asset_properties":  return GetAssetProperties(p);
                case "set_asset_property":    return SetAssetProperty(p);
                case "set_ui_text":           return SetUiText(p);
                case "create_ui":             return CreateUi(p);
                case "execute_menu_item":     return ExecuteMenuItem(p);
                case "get_console_logs":      return getLogs((int?)p["count"] ?? 50, (string)p["type"]);
                case "refresh_assets":        AssetDatabase.Refresh(); return Ok("refreshed");
                case "create_folder":         return CreateFolder(p);
                case "list_assets":           return ListAssets(p);
                case "save_scene":            EditorSceneManager.SaveOpenScenes(); return Ok("saved");
                // ---- script (C# source) editing — full delegation over MCP ----
                case "read_script":           return ReadScript(p);
                case "write_script":          return WriteScript(p);
                case "create_script":         return WriteScript(p);   // alias: write creates if missing
                case "delete_script":         return DeleteScript(p);
                case "list_scripts":          return ListScripts(p);
                case "get_project_path":      return new JObject {
                                                  ["dataPath"] = Application.dataPath,
                                                  ["projectRoot"] = System.IO.Directory.GetParent(Application.dataPath)?.FullName?.Replace('\\','/') };
                case "recompile":             AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate); return Ok("recompiling");
                default: throw new Exception("Unknown command: " + command);
            }
        }

        // ----------------------------------------------------------------- scene queries

        static JToken GetHierarchy(JObject p)
        {
            int maxDepth = (int?)p["depth"] ?? 6;
            var rootPath = (string)p["root"];
            var arr = new JArray();
            if (!string.IsNullOrEmpty(rootPath))
            {
                var go = FindGo(rootPath) ?? throw new Exception("Not found: " + rootPath);
                arr.Add(NodeOf(go.transform, maxDepth));
            }
            else
            {
                foreach (var r in Roots()) arr.Add(NodeOf(r.transform, maxDepth));
            }
            return new JObject { ["scene"] = SceneManager.GetActiveScene().name, ["objects"] = arr };
        }

        static JObject NodeOf(Transform t, int depth)
        {
            var node = new JObject
            {
                ["name"] = t.name,
                ["path"] = PathOf(t),
                ["active"] = t.gameObject.activeSelf,
                ["components"] = new JArray(t.GetComponents<Component>()
                    .Where(c => c != null).Select(c => (JToken)c.GetType().Name))
            };
            if (depth > 0 && t.childCount > 0)
            {
                var kids = new JArray();
                foreach (Transform child in t) kids.Add(NodeOf(child, depth - 1));
                node["children"] = kids;
            }
            return node;
        }

        static JToken Find(JObject p)
        {
            string name = (string)p["name"];
            var arr = new JArray();
            foreach (var r in Roots()) FindRecursive(r.transform, name, arr);
            return new JObject { ["matches"] = arr };
        }

        static void FindRecursive(Transform t, string name, JArray into)
        {
            if (t.name == name)
                into.Add(new JObject { ["path"] = PathOf(t), ["active"] = t.gameObject.activeSelf });
            foreach (Transform c in t) FindRecursive(c, name, into);
        }

        // ----------------------------------------------------------------- mutations

        static JToken CreateGameObject(JObject p)
        {
            string name = (string)p["name"] ?? "GameObject";
            string primitive = (string)p["primitive"];
            GameObject go = !string.IsNullOrEmpty(primitive)
                ? GameObject.CreatePrimitive((PrimitiveType)Enum.Parse(typeof(PrimitiveType), primitive, true))
                : new GameObject(name);
            go.name = name;

            var parentPath = (string)p["parent"];
            if (!string.IsNullOrEmpty(parentPath))
            {
                var parent = FindGo(parentPath) ?? throw new Exception("Parent not found: " + parentPath);
                go.transform.SetParent(parent.transform, false);
            }
            Undo.RegisterCreatedObjectUndo(go, "MCP Create " + name);
            return new JObject { ["path"] = PathOf(go.transform) };
        }

        static JToken DeleteGameObject(JObject p)
        {
            var go = FindGo((string)p["path"]) ?? throw new Exception("Not found: " + p["path"]);
            Undo.DestroyObjectImmediate(go);
            return Ok("deleted");
        }

        static JToken SetTransform(JObject p)
        {
            var go = FindGo((string)p["path"]) ?? throw new Exception("Not found: " + p["path"]);
            Undo.RecordObject(go.transform, "MCP SetTransform");
            bool local = (bool?)p["local"] ?? true;
            if (p["position"] != null)
            {
                var v = ToVector3(p["position"]);
                if (local) go.transform.localPosition = v; else go.transform.position = v;
            }
            if (p["rotation"] != null)
            {
                var v = ToVector3(p["rotation"]);
                if (local) go.transform.localEulerAngles = v; else go.transform.eulerAngles = v;
            }
            if (p["scale"] != null) go.transform.localScale = ToVector3(p["scale"]);
            EditorUtility.SetDirty(go);
            return Ok("set");
        }

        static JToken AddComponent(JObject p)
        {
            var go = FindGo((string)p["path"]) ?? throw new Exception("Not found: " + p["path"]);
            var type = ResolveType((string)p["type"]) ?? throw new Exception("Type not found: " + p["type"]);
            var c = Undo.AddComponent(go, type);
            return new JObject { ["added"] = c.GetType().FullName };
        }

        static JToken GetComponents(JObject p)
        {
            var go = FindGo((string)p["path"]) ?? throw new Exception("Not found: " + p["path"]);
            var arr = new JArray();
            foreach (var c in go.GetComponents<Component>())
            {
                if (c == null) continue;
                var co = new JObject { ["type"] = c.GetType().Name };
                var props = new JObject();
                var so = new SerializedObject(c);
                var it = so.GetIterator();
                bool enter = true;
                while (it.NextVisible(enter))
                {
                    enter = false;
                    if (it.name == "m_Script") continue;
                    props[it.name] = SerializedValueToString(it);
                }
                co["properties"] = props;
                arr.Add(co);
            }
            return new JObject { ["components"] = arr };
        }

        static JToken SetComponentProperty(JObject p)
        {
            var go = FindGo((string)p["path"]) ?? throw new Exception("Not found: " + p["path"]);
            string compName = (string)p["component"];
            string propName = (string)p["property"];
            var token = p["value"];

            var comp = go.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name == compName)
                       ?? throw new Exception("Component not found: " + compName);

            var so = new SerializedObject(comp);
            var prop = so.FindProperty(propName) ?? throw new Exception("Property not found: " + propName);
            Undo.RecordObject(comp, "MCP SetProperty");
            ApplyValue(prop, token);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(comp);
            return new JObject { ["set"] = propName, ["component"] = compName };
        }

        // ----------------------------------------------------------------- asset properties (ScriptableObjects)

        // Read every serialized field of an asset (e.g. a CharacterProfile / DialogueScript / GameConfig).
        // Keys are full property paths (e.g. "nodes.Array.data[0].text") usable by set_asset_property.
        static JToken GetAssetProperties(JObject p)
        {
            string path = (string)p["path"] ?? throw new Exception("path required (Assets/...)");
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path)
                        ?? throw new Exception("Asset not found: " + path);
            var so = new SerializedObject(asset);
            var props = new JObject();
            var it = so.GetIterator();
            bool enter = true;
            while (it.NextVisible(enter))
            {
                enter = false;
                if (it.name == "m_Script") continue;
                props[it.propertyPath] = SerializedValueToString(it);
            }
            return new JObject { ["asset"] = path, ["type"] = asset.GetType().Name, ["properties"] = props };
        }

        // Set one serialized field on an asset by property path. Mirrors set_component_property
        // but targets a ScriptableObject/asset on disk (persona text, intro lines, game config, ...).
        static JToken SetAssetProperty(JObject p)
        {
            string path = (string)p["path"] ?? throw new Exception("path required (Assets/...)");
            string propName = (string)p["property"] ?? throw new Exception("property required");
            var asset = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path)
                        ?? throw new Exception("Asset not found: " + path);
            var so = new SerializedObject(asset);
            var prop = so.FindProperty(propName) ?? throw new Exception("Property not found: " + propName);
            Undo.RecordObject(asset, "MCP SetAssetProperty");
            ApplyValue(prop, p["value"]);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            return new JObject { ["set"] = propName, ["asset"] = path };
        }

        // ----------------------------------------------------------------- UI helpers

        static JToken SetUiText(JObject p)
        {
            var go = FindGo((string)p["path"]) ?? throw new Exception("Not found: " + p["path"]);
            string text = (string)p["text"] ?? "";

            var legacy = go.GetComponent<Text>();
            if (legacy != null) { Undo.RecordObject(legacy, "MCP SetText"); legacy.text = text; EditorUtility.SetDirty(legacy); return Ok("set (UI.Text)"); }

            // TMP via reflection so we don't hard-depend on the assembly.
            var tmp = go.GetComponents<Component>().FirstOrDefault(c => c != null && c.GetType().Name.Contains("TextMeshPro"));
            if (tmp != null)
            {
                var prop = tmp.GetType().GetProperty("text");
                if (prop != null) { Undo.RecordObject(tmp, "MCP SetText"); prop.SetValue(tmp, text); EditorUtility.SetDirty(tmp); return Ok("set (TMP)"); }
            }
            throw new Exception("No Text/TMP component on " + p["path"]);
        }

        static JToken CreateUi(JObject p)
        {
            string kind = ((string)p["kind"] ?? "Text").ToLowerInvariant();
            string name = (string)p["name"] ?? kind;
            Transform parent = ResolveCanvasParent((string)p["parent"]);

            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            switch (kind)
            {
                case "panel":  go.AddComponent<Image>().color = new Color(0, 0, 0, 0.6f); Stretch(go); break;
                case "image":  go.AddComponent<Image>(); break;
                case "text":
                    var t = go.AddComponent<Text>(); t.font = font; t.text = (string)p["text"] ?? "Text";
                    t.color = Color.white; t.alignment = TextAnchor.MiddleCenter; break;
                case "button":
                    var img = go.AddComponent<Image>(); var btn = go.AddComponent<Button>(); btn.targetGraphic = img;
                    var labelGo = new GameObject("Text", typeof(RectTransform)); labelGo.transform.SetParent(go.transform, false);
                    var lt = labelGo.AddComponent<Text>(); lt.font = font; lt.text = (string)p["text"] ?? "Button";
                    lt.alignment = TextAnchor.MiddleCenter; lt.color = Color.black; Stretch(labelGo); break;
                default: throw new Exception("Unknown ui kind: " + kind);
            }
            Undo.RegisterCreatedObjectUndo(go, "MCP Create UI");
            return new JObject { ["path"] = PathOf(go.transform) };
        }

        static Transform ResolveCanvasParent(string parentPath)
        {
            if (!string.IsNullOrEmpty(parentPath))
                return (FindGo(parentPath) ?? throw new Exception("Parent not found: " + parentPath)).transform;

            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
            if (canvas == null)
            {
                var cgo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                cgo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
                Undo.RegisterCreatedObjectUndo(cgo, "MCP Create Canvas");
                canvas = cgo.GetComponent<Canvas>();
                if (UnityEngine.Object.FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
                {
                    var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
                    Undo.RegisterCreatedObjectUndo(es, "MCP Create EventSystem");
                }
            }
            return canvas.transform;
        }

        static void Stretch(GameObject go)
        {
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
        }

        // ----------------------------------------------------------------- assets / menu

        static JToken ExecuteMenuItem(JObject p)
        {
            string path = (string)p["menu_path"] ?? throw new Exception("menu_path required");
            bool ok = EditorApplication.ExecuteMenuItem(path);
            return new JObject { ["executed"] = ok, ["menu_path"] = path };
        }

        static JToken CreateFolder(JObject p)
        {
            string path = (string)p["path"] ?? throw new Exception("path required (e.g. Assets/Foo)");
            if (AssetDatabase.IsValidFolder(path)) return Ok("exists");
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = System.IO.Path.GetFileName(path);
            var guid = AssetDatabase.CreateFolder(parent, leaf);
            return new JObject { ["created"] = AssetDatabase.GUIDToAssetPath(guid) };
        }

        static JToken ListAssets(JObject p)
        {
            string folder = (string)p["folder"] ?? "Assets";
            string filter = (string)p["filter"] ?? "";
            var arr = new JArray();
            foreach (var g in AssetDatabase.FindAssets(filter, new[] { folder }))
                arr.Add(AssetDatabase.GUIDToAssetPath(g));
            return new JObject { ["assets"] = arr };
        }

        // ----------------------------------------------------------------- script (C#) editing

        // Resolve a project-relative path (e.g. "Assets/Scripts/Foo.cs") to an absolute path,
        // refusing anything that escapes the project root (path-traversal guard).
        static string ResolveProjectPath(string rel)
        {
            if (string.IsNullOrWhiteSpace(rel)) throw new Exception("path required (e.g. Assets/Scripts/Foo.cs)");
            string root = System.IO.Directory.GetParent(Application.dataPath).FullName.Replace('\\', '/').TrimEnd('/');
            string full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, rel)).Replace('\\', '/');
            if (!full.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase) &&
                !full.Equals(root, StringComparison.OrdinalIgnoreCase))
                throw new Exception("path escapes project root: " + rel);
            return full;
        }

        static JToken ReadScript(JObject p)
        {
            string rel = (string)p["path"];
            string full = ResolveProjectPath(rel);
            if (!System.IO.File.Exists(full)) throw new Exception("File not found: " + rel);
            string text = System.IO.File.ReadAllText(full);
            return new JObject { ["path"] = rel, ["content"] = text, ["bytes"] = text.Length };
        }

        // Write (or create) a source file, then import it so Unity recompiles.
        static JToken WriteScript(JObject p)
        {
            string rel = (string)p["path"];
            string full = ResolveProjectPath(rel);
            string content = (string)p["content"] ?? "";
            bool overwrite = (bool?)p["overwrite"] ?? true;
            bool existed = System.IO.File.Exists(full);
            if (existed && !overwrite) throw new Exception("File exists (set overwrite=true): " + rel);

            string dir = System.IO.Path.GetDirectoryName(full);
            if (!System.IO.Directory.Exists(dir)) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(full, content, new System.Text.UTF8Encoding(false));

            string assetPath = rel.Replace('\\', '/');
            if (assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            else
                AssetDatabase.Refresh();
            return new JObject { ["path"] = rel, ["created"] = !existed, ["bytes"] = content.Length };
        }

        static JToken DeleteScript(JObject p)
        {
            string rel = (string)p["path"];
            string assetPath = (rel ?? "").Replace('\\', '/');
            if (assetPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                if (!AssetDatabase.DeleteAsset(assetPath)) throw new Exception("Delete failed: " + rel);
            }
            else
            {
                string full = ResolveProjectPath(rel);
                if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
            }
            return Ok("deleted");
        }

        static JToken ListScripts(JObject p)
        {
            string folder = (string)p["folder"] ?? "Assets";
            string full = ResolveProjectPath(folder);
            var arr = new JArray();
            if (System.IO.Directory.Exists(full))
                foreach (var f in System.IO.Directory.GetFiles(full, "*.cs", System.IO.SearchOption.AllDirectories))
                    arr.Add(f.Replace('\\', '/'));
            return new JObject { ["folder"] = folder, ["count"] = arr.Count, ["scripts"] = arr };
        }

        // ----------------------------------------------------------------- value mapping

        static void ApplyValue(SerializedProperty prop, JToken token)
        {
            switch (prop.propertyType)
            {
                case SerializedPropertyType.Integer:   prop.intValue = (int)token; break;
                case SerializedPropertyType.ArraySize: prop.intValue = (int)token; break; // 리스트/배열 크기 조절(.Array.size)
                case SerializedPropertyType.Boolean:   prop.boolValue = (bool)token; break;
                case SerializedPropertyType.Float:     prop.floatValue = (float)token; break;
                case SerializedPropertyType.String:    prop.stringValue = (string)token; break;
                case SerializedPropertyType.Color:     prop.colorValue = ToColor(token); break;
                case SerializedPropertyType.Vector2:   prop.vector2Value = ToVector3(token); break;
                case SerializedPropertyType.Vector3:   prop.vector3Value = ToVector3(token); break;
                case SerializedPropertyType.Vector4:   { var v = ToVector3(token); prop.vector4Value = new Vector4(v.x, v.y, v.z, 0); break; }
                case SerializedPropertyType.ObjectReference: prop.objectReferenceValue = ResolveObjectRef(token); break;
                case SerializedPropertyType.Enum:
                    if (token.Type == JTokenType.Integer) prop.enumValueIndex = (int)token;
                    else { int idx = Array.IndexOf(prop.enumNames, (string)token); if (idx >= 0) prop.enumValueIndex = idx; }
                    break;
                default: throw new Exception("Unsupported property type: " + prop.propertyType);
            }
        }

        // Resolve an object-reference value from a string token: an asset path ("Assets/...")
        // loads the asset; anything else is treated as a scene GameObject path. null/"" clears it.
        static UnityEngine.Object ResolveObjectRef(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return null;
            string s = (string)token;
            if (string.IsNullOrEmpty(s)) return null;
            if (s.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(s)
                       ?? throw new Exception("Asset not found at path: " + s);
            return FindGo(s) ?? throw new Exception("Object reference target not found: " + s);
        }

        static string SerializedValueToString(SerializedProperty it)
        {
            return it.propertyType switch
            {
                SerializedPropertyType.Integer => it.intValue.ToString(),
                SerializedPropertyType.Boolean => it.boolValue.ToString(),
                SerializedPropertyType.Float => it.floatValue.ToString("0.###"),
                SerializedPropertyType.String => it.stringValue,
                SerializedPropertyType.Color => it.colorValue.ToString(),
                SerializedPropertyType.Vector2 => it.vector2Value.ToString(),
                SerializedPropertyType.Vector3 => it.vector3Value.ToString(),
                SerializedPropertyType.Enum => it.enumValueIndex >= 0 && it.enumValueIndex < it.enumNames.Length ? it.enumNames[it.enumValueIndex] : it.enumValueIndex.ToString(),
                SerializedPropertyType.ObjectReference => it.objectReferenceValue ? it.objectReferenceValue.name : "null",
                _ => "(" + it.propertyType + ")"
            };
        }

        static Vector3 ToVector3(JToken t)
        {
            if (t is JArray a) return new Vector3((float)a[0], (float)a[1], a.Count > 2 ? (float)a[2] : 0);
            return new Vector3((float)(t["x"] ?? 0), (float)(t["y"] ?? 0), (float)(t["z"] ?? 0));
        }

        static Color ToColor(JToken t)
        {
            if (t is JArray a) return new Color((float)a[0], (float)a[1], (float)a[2], a.Count > 3 ? (float)a[3] : 1);
            return new Color((float)(t["r"] ?? 0), (float)(t["g"] ?? 0), (float)(t["b"] ?? 0), (float)(t["a"] ?? 1));
        }

        // ----------------------------------------------------------------- utilities

        static GameObject[] _none = Array.Empty<GameObject>();
        static GameObject[] Roots()
        {
            var scene = SceneManager.GetActiveScene();
            return scene.IsValid() ? scene.GetRootGameObjects() : _none;
        }

        static GameObject FindGo(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int slash = path.IndexOf('/');
            if (slash >= 0)
            {
                string rootName = path.Substring(0, slash);
                string rest = path.Substring(slash + 1);
                foreach (var r in Roots())
                    if (r.name == rootName)
                    {
                        var found = r.transform.Find(rest);
                        if (found) return found.gameObject;
                    }
                return null;
            }
            foreach (var r in Roots())
            {
                var f = Dfs(r.transform, path);
                if (f) return f;
            }
            return null;
        }

        static GameObject Dfs(Transform t, string name)
        {
            if (t.name == name) return t.gameObject;
            foreach (Transform c in t) { var f = Dfs(c, name); if (f) return f; }
            return null;
        }

        static string PathOf(Transform t)
        {
            var stack = new Stack<string>();
            while (t != null) { stack.Push(t.name); t = t.parent; }
            return string.Join("/", stack);
        }

        static Type ResolveType(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            string[] candidates = { name, "UnityEngine." + name, "UnityEngine.UI." + name, "TMPro." + name };
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                foreach (var c in candidates)
                {
                    var t = asm.GetType(c);
                    if (t != null) return t;
                }
            // last resort: match by simple name
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); } catch { continue; }
                foreach (var t in types)
                    if (t.Name == name && typeof(Component).IsAssignableFrom(t)) return t;
            }
            return null;
        }

        static JObject Ok(string msg) => new() { ["status"] = msg };
    }
}
