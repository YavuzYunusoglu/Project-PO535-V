using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace UIFeedback
{
    // The room and its hit targets stay in a centered 16:9 frame. Only the gutters
    // sample the artwork, fading towards the display edges without stretching the room.
    [RequireComponent(typeof(CanvasRenderer))]
    public class BackgroundEdges : Graphic
    {
        [SerializeField, Tooltip("The main menu or examination room artwork.")]
        private Image background;
        [SerializeField, Tooltip("Optional bedroom artwork, visible before the shift.")]
        private Image bedroom;

        private Image activeRoom;

        public override Texture mainTexture => activeRoom != null && activeRoom.sprite != null
            ? activeRoom.sprite.texture : Texture2D.whiteTexture;

        protected override void OnEnable()
        {
            base.OnEnable();
            RefreshRoom();
        }

        private void LateUpdate() => RefreshRoom();

        private void RefreshRoom()
        {
            var room = bedroom != null && bedroom.isActiveAndEnabled ? bedroom : background;
            if (room == activeRoom) return;
            activeRoom = room;
            SetAllDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (activeRoom == null || activeRoom.sprite == null) return;

            var screen = rectTransform.rect;
            var half = canvas.rootCanvas.GetComponent<CanvasScaler>().referenceResolution * 0.5f;
            var source = activeRoom.rectTransform;
            var bounds = source.rect;
            bounds.position += (Vector2)rectTransform.InverseTransformPoint(source.position);
            var uv = DataUtility.GetOuterUV(activeRoom.sprite);

            // Reflect a limited strip so a second door or radio never appears in the gutters.
            Vector2 Sample(Vector2 point)
            {
                var x = Mathf.InverseLerp(bounds.xMin, bounds.xMax, point.x);
                var y = Mathf.InverseLerp(bounds.yMin, bounds.yMax, point.y);
                return new Vector2(Mathf.Lerp(uv.x, uv.z, x), Mathf.Lerp(uv.y, uv.w, y));
            }

            void Strip(Vector2 a, Vector2 b, Vector2 outward, float depth)
            {
                if (outward.sqrMagnitude < 0.01f) return;
                var inset = Vector2.ClampMagnitude(outward, depth);
                var first = mesh.currentVertCount;
                Color32 near = new Color(0.66f, 0.66f, 0.66f);
                Color32 far = new Color(0.21f, 0.21f, 0.21f);
                mesh.AddVert(a, near, Sample(a));
                mesh.AddVert(b, near, Sample(b));
                mesh.AddVert(b + outward, far, Sample(b - inset));
                mesh.AddVert(a + outward, far, Sample(a - inset));
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first, first + 2, first + 3);
            }

            var topLeft = new Vector2(-half.x, half.y);
            var bottomRight = -topLeft;
            var extra = Vector2.Max(Vector2.zero, screen.size * 0.5f - half);
            Strip(-half, topLeft, Vector2.left * extra.x, 220f);
            Strip(half, bottomRight, Vector2.right * extra.x, 220f);
            Strip(topLeft, half, Vector2.up * extra.y, 64f);
            Strip(bottomRight, -half, Vector2.down * extra.y, 80f);
        }
    }
}
