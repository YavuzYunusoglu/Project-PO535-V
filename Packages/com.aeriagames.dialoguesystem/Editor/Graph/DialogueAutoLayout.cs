using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DialogueSystem.Editor
{
    // Places nodes in columns by their distance from the start node (the JSON has no positions).
    public static class DialogueAutoLayout
    {
        public const float ColumnWidth = 360f;
        public const float RowHeight = 230f;

        public static void LayoutAll(DialogueGraph graph)
        {
            var depth = new Dictionary<string, int>();
            var order = new List<DialogueNode>();
            var queue = new Queue<DialogueNode>();

            var start = graph.FindNode(graph.startNodeId);
            if (start != null)
            {
                depth[start.id] = 0;
                queue.Enqueue(start);
            }

            // Breadth first: loops back to earlier nodes are ignored.
            while (queue.Count > 0)
            {
                var node = queue.Dequeue();
                order.Add(node);
                for (var i = 0; i < node.OutputCount; i++)
                {
                    var target = graph.FindNode(node.GetOutput(i));
                    if (target == null || depth.ContainsKey(target.id)) continue;
                    depth[target.id] = depth[node.id] + 1;
                    queue.Enqueue(target);
                }
            }

            // Unreachable nodes go to an extra column.
            var lastColumn = depth.Count > 0 ? depth.Values.Max() + 1 : 0;
            foreach (var node in graph.nodes)
            {
                if (node == null || string.IsNullOrEmpty(node.id) || depth.ContainsKey(node.id)) continue;
                depth[node.id] = lastColumn;
                order.Add(node);
            }

            foreach (var column in order.GroupBy(n => depth[n.id]))
            {
                var nodes = column.ToList();
                for (var row = 0; row < nodes.Count; row++)
                    nodes[row].editorPosition = new Vector2(column.Key * ColumnWidth, (row - (nodes.Count - 1) * 0.5f) * RowHeight);
            }

            graph.startNodePosition = new Vector2(-ColumnWidth * 0.6f, 0f);
        }

        // Puts new nodes next to a node that points to them.
        public static void PlaceNew(DialogueGraph graph, List<DialogueNode> newNodes)
        {
            var placed = new HashSet<DialogueNode>(graph.nodes.Where(n => n != null && !newNodes.Contains(n)));
            var fallbackX = placed.Count > 0 ? placed.Max(n => n.editorPosition.x) + ColumnWidth : 0f;
            var fallbackRow = 0;
            var childCount = new Dictionary<DialogueNode, int>();

            // Several passes so chains of new nodes are placed one after another.
            var remaining = new List<DialogueNode>(newNodes);
            for (var pass = 0; pass < newNodes.Count && remaining.Count > 0; pass++)
            {
                foreach (var node in remaining.ToList())
                {
                    var parent = placed.FirstOrDefault(p => Enumerable.Range(0, p.OutputCount).Any(i => p.GetOutput(i) == node.id));
                    if (parent == null) continue;
                    childCount.TryGetValue(parent, out var index);
                    childCount[parent] = index + 1;
                    node.editorPosition = parent.editorPosition + new Vector2(ColumnWidth, index * RowHeight * 0.6f);
                    placed.Add(node);
                    remaining.Remove(node);
                }
            }

            foreach (var node in remaining)
                node.editorPosition = new Vector2(fallbackX, fallbackRow++ * RowHeight);
        }
    }
}
