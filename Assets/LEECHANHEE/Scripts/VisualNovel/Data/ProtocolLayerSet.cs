using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace VisualNovel.Data
{
    /// <summary>
    /// One layer of the 13-layer hierarchical prompt. The text comes from a TextAsset
    /// (the 00..12 protocol JSON files) unless an inline override is filled in.
    /// </summary>
    [Serializable]
    public class ProtocolLayer
    {
        public string label = "Layer";
        [Tooltip("Lower number = higher priority (placed earlier / stronger). Matches the 00..12 numbering.")]
        public int priority = 0;
        public bool enabled = true;

        [Tooltip("Source text for this layer (one of the protocol JSON files).")]
        public TextAsset file;

        [Tooltip("If non-empty, this text is used INSTEAD of the file. Edit freely here to tweak a layer.")]
        [TextArea(3, 20)]
        public string inlineOverride = "";

        public string ResolveText()
        {
            if (!string.IsNullOrWhiteSpace(inlineOverride)) return inlineOverride;
            return file != null ? file.text : "";
        }
    }

    /// <summary>
    /// The ordered, toggleable stack of protocol layers (global rules shared by all characters).
    /// Assembled into the top of every system prompt by <see cref="PromptBuilder"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "ProtocolLayerSet", menuName = "Visual Novel/Protocol Layer Set")]
    public class ProtocolLayerSet : ScriptableObject
    {
        public List<ProtocolLayer> layers = new();

        /// <summary>Enabled layers, ordered by priority then list order.</summary>
        public IEnumerable<ProtocolLayer> OrderedEnabled()
        {
            var list = new List<ProtocolLayer>(layers);
            list.Sort((a, b) => a.priority.CompareTo(b.priority));
            foreach (var l in list) if (l.enabled) yield return l;
        }

        /// <summary>Concatenate every enabled layer into one block of protocol text.</summary>
        public string Assemble()
        {
            var sb = new StringBuilder(4096);
            foreach (var layer in OrderedEnabled())
            {
                string text = layer.ResolveText();
                if (string.IsNullOrWhiteSpace(text)) continue;
                sb.Append("### [P").Append(layer.priority).Append("] ").AppendLine(layer.label);
                sb.AppendLine(text.Trim());
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
