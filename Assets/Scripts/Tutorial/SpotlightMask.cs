using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Tutorial
{
    // Dark layer with any number of rectangular holes. Clicks go through the holes and stop everywhere else.
    [RequireComponent(typeof(CanvasRenderer))]
    public class SpotlightMask : MaskableGraphic, ICanvasRaycastFilter
    {
        private readonly List<Rect> holes = new();
        private readonly List<float> xs = new();
        private readonly List<float> ys = new();

        // Rects in this graphic's local space.
        public void SetHoles(List<Rect> rects)
        {
            holes.Clear();
            holes.AddRange(rects);
            SetVerticesDirty();
        }

        // Splits the screen on every hole edge and fills the cells that are outside all holes.
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var area = rectTransform.rect;
            xs.Clear();
            ys.Clear();
            xs.Add(area.xMin); xs.Add(area.xMax);
            ys.Add(area.yMin); ys.Add(area.yMax);
            foreach (var hole in holes)
            {
                xs.Add(Mathf.Clamp(hole.xMin, area.xMin, area.xMax));
                xs.Add(Mathf.Clamp(hole.xMax, area.xMin, area.xMax));
                ys.Add(Mathf.Clamp(hole.yMin, area.yMin, area.yMax));
                ys.Add(Mathf.Clamp(hole.yMax, area.yMin, area.yMax));
            }
            xs.Sort();
            ys.Sort();

            for (var i = 0; i < xs.Count - 1; i++)
            {
                if (xs[i + 1] - xs[i] <= 0f) continue;
                for (var j = 0; j < ys.Count - 1; j++)
                {
                    if (ys[j + 1] - ys[j] <= 0f) continue;
                    var center = new Vector2((xs[i] + xs[i + 1]) * 0.5f, (ys[j] + ys[j + 1]) * 0.5f);
                    if (InHole(center)) continue;
                    AddQuad(vh, xs[i], ys[j], xs[i + 1], ys[j + 1]);
                }
            }
        }

        public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out var local)) return true;
            return !InHole(local);
        }

        private bool InHole(Vector2 point)
        {
            foreach (var hole in holes)
                if (hole.Contains(point)) return true;
            return false;
        }

        private void AddQuad(VertexHelper vh, float xMin, float yMin, float xMax, float yMax)
        {
            var start = vh.currentVertCount;
            var c = (Color32)color;
            vh.AddVert(new Vector3(xMin, yMin), c, Vector2.zero);
            vh.AddVert(new Vector3(xMin, yMax), c, Vector2.up);
            vh.AddVert(new Vector3(xMax, yMax), c, Vector2.one);
            vh.AddVert(new Vector3(xMax, yMin), c, Vector2.right);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start + 2, start + 3, start);
        }
    }
}
