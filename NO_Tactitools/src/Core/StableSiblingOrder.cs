using System;
using System.Collections.Generic;
using UnityEngine;

namespace NO_Tactitools.Core;

// Collect the original first/last moves, then apply only differing final indices.
// This preserves row order without dirtying a stable layout every refresh.
internal static class StableSiblingOrder {
    [ThreadStatic] static List<Transform> order;
    [ThreadStatic] static Transform parent;
    [ThreadStatic] static int depth;

    internal readonly struct Scope : IDisposable {
        public void Dispose() {
            try { if (depth == 1) Flush(); }
            finally { depth = Math.Max(0, depth - 1); }
        }
    }

    internal static Scope Begin() {
        if (depth > 0) Flush();
        depth++;
        order ??= new List<Transform>();
        return new Scope();
    }

    internal static void Move(Transform item, bool first) {
        if (item == null) return;
        if (depth != 1 || item.parent == null) {
            if (first) item.SetAsFirstSibling(); else item.SetAsLastSibling();
            return;
        }
        if (parent != item.parent) {
            Flush(); parent = item.parent;
            for (int i = 0; i < parent.childCount; i++) order.Add(parent.GetChild(i));
        }
        order.Remove(item);
        if (first) order.Insert(0, item); else order.Add(item);
    }

    static void Flush() {
        try {
            int index = 0;
            if (order != null) foreach (var item in order) {
                if (item == null) continue;
                if (item.GetSiblingIndex() != index) item.SetSiblingIndex(index);
                index++;
            }
        } finally { order?.Clear(); parent = null; }
    }
}
