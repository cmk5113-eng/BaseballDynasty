using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // An original, scalable baseball field diagram. No external image or font assets are required.
    public sealed class LineupDiamondGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var rect = rectTransform.rect;
            Vector2 V(float x, float y) => new Vector2(rect.xMin + x * rect.width, rect.yMin + y * rect.height);
            void Triangle(Vector2 a, Vector2 b, Vector2 c, Color32 tint)
            {
                int n = vh.currentVertCount;
                vh.AddVert(a, tint, Vector2.zero); vh.AddVert(b, tint, Vector2.zero); vh.AddVert(c, tint, Vector2.zero);
                vh.AddTriangle(n, n + 1, n + 2);
            }
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color32 tint)
            {
                Triangle(a, b, c, tint); Triangle(a, c, d, tint);
            }
            void Line(Vector2 a, Vector2 b, float width, Color32 tint)
            {
                var delta = b - a;
                if (delta.sqrMagnitude < .0001f) return;
                var n = new Vector2(-delta.y, delta.x).normalized * width * .5f;
                Quad(a - n, b - n, b + n, a + n, tint);
            }
            void Ellipse(float x, float y, float rx, float ry, Color32 tint)
            {
                var center = V(x, y);
                for (int i = 0; i < 32; i++)
                {
                    float a = i * Mathf.PI * 2f / 32f, b = (i + 1) * Mathf.PI * 2f / 32f;
                    Triangle(center, V(x + Mathf.Cos(a) * rx, y + Mathf.Sin(a) * ry),
                        V(x + Mathf.Cos(b) * rx, y + Mathf.Sin(b) * ry), tint);
                }
            }

            var grassA = new Color32(27, 89, 63, 255);
            var grassB = new Color32(30, 97, 69, 255);
            var dirt = new Color32(156, 115, 76, 255);
            var chalk = new Color32(228, 231, 206, 240);
            Vector2 home = V(.5f, .145f), third = V(.28f, .395f), second = V(.5f, .645f), first = V(.72f, .395f);
            // Sector with alternating mowing stripes and a subtle warning track.
            Vector2 Fence(float angle, float scale) =>
                V(.5f + Mathf.Sin(angle) * .59f * scale, .145f + Mathf.Cos(angle) * .81f * scale);
            const int divisions = 16;
            float start = -.99f, end = .99f;
            for (int i = 0; i < divisions; i++)
            {
                float a = Mathf.Lerp(start, end, i / (float)divisions);
                float b = Mathf.Lerp(start, end, (i + 1) / (float)divisions);
                Triangle(home, Fence(a, .94f), Fence(b, .94f), i % 2 == 0 ? grassA : grassB);
                Quad(Fence(a, .94f), Fence(a, 1f), Fence(b, 1f), Fence(b, .94f), new Color32(93, 112, 72, 255));
                Line(Fence(a, 1f), Fence(b, 1f), 2.0f, new Color32(146, 193, 151, 170));
            }

            // Infield dirt, grass, foul lines and bases.
            Quad(home, third, second, first, dirt);
            Quad(V(.5f, .225f), V(.35f, .395f), V(.5f, .565f), V(.65f, .395f), grassA);
            Ellipse(.5f, .39f, .048f, .062f, dirt);
            Line(home, Fence(start, 1f), 2.3f, chalk);
            Line(home, Fence(end, 1f), 2.3f, chalk);
            Line(third, second, 1.5f, chalk);
            Line(second, first, 1.5f, chalk);
            void Base(float x, float y)
            {
                Quad(V(x, y + .017f), V(x - .015f, y), V(x, y - .017f), V(x + .015f, y), chalk);
            }
            Base(.5f, .145f); Base(.28f, .395f); Base(.5f, .645f); Base(.72f, .395f);
            Line(V(.483f, .39f), V(.517f, .39f), 3f, chalk);
        }
    }

}
