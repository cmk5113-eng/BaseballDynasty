using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // An original lightweight 2D jersey mesh. No textures, per-game simulations or external artwork.
    public sealed class UniformJerseyGraphic : MaskableGraphic
    {
        private UniformDesign _design;
        private bool _back;
        public void Configure(UniformDesign design, bool back)
        {
            _design = design; _back = back; raycastTarget = false; SetVerticesDirty();
        }
        private Vector3 Point(float x, float y)
        {
            Rect r = GetPixelAdjustedRect();
            return new Vector3(r.x + x * r.width, r.y + y * r.height);
        }
        private void Poly(VertexHelper vh, Color color, params Vector2[] points)
        {
            int start = vh.currentVertCount;
            foreach (var v in points) vh.AddVert(Point(v.x, v.y), color, Vector2.zero);
            for (int i = 1; i + 1 < points.Length; i++) vh.AddTriangle(start, start + i, start + i + 1);
        }
        private static Vector2 V(float x, float y) => new Vector2(x, y);
        private void Box(VertexHelper vh, Color color, float x0, float y0, float x1, float y1) =>
            Poly(vh, color, V(x0,y0), V(x1,y0), V(x1,y1), V(x0,y1));
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_design == null || !_design.IsValid()) return;
            Color fabric = UniformCatalog.ColorOf(_design.FabricRgb), trim = UniformCatalog.ColorOf(_design.TrimRgb);
            Color shade = Color.Lerp(fabric, Color.black, .14f), seam = Color.Lerp(fabric, Color.black, .22f);
            Color softTrim = Color.Lerp(fabric, trim, .58f);
            Color sleeve = _design.Pattern == UniformPattern.ContrastSleeves ? trim : fabric;
            Color sleeveShade = Color.Lerp(sleeve, Color.black, .17f);

            // Shadow and sleeve silhouette.
            Poly(vh, new Color(0,0,0,.24f), V(.27f,.095f), V(.76f,.095f), V(.77f,.49f), V(.25f,.49f));
            Poly(vh, sleeve, V(.31f,.86f), V(.15f,.79f), V(.035f,.59f), V(.22f,.49f), V(.32f,.63f));
            Poly(vh, sleeve, V(.69f,.86f), V(.85f,.79f), V(.965f,.59f), V(.78f,.49f), V(.68f,.63f));
            Poly(vh, sleeveShade, V(.035f,.59f), V(.22f,.49f), V(.27f,.56f), V(.075f,.66f));
            Poly(vh, sleeveShade, V(.965f,.59f), V(.78f,.49f), V(.73f,.56f), V(.925f,.66f));
            Color cuff = _design.Pattern == UniformPattern.ContrastSleeves ? fabric : trim;
            Poly(vh, cuff, V(.035f,.59f), V(.22f,.49f), V(.235f,.515f), V(.05f,.615f));
            Poly(vh, cuff, V(.965f,.59f), V(.78f,.49f), V(.765f,.515f), V(.95f,.615f));

            // The body, cut from original geometry; all pattern elements remain within its bounds.
            Poly(vh, shade, V(.238f,.12f), V(.762f,.12f), V(.73f,.68f), V(.69f,.86f), V(.31f,.86f), V(.27f,.68f));
            Poly(vh, fabric, V(.265f,.14f), V(.735f,.14f), V(.711f,.69f), V(.68f,.85f), V(.32f,.85f), V(.289f,.69f));
            if (_design.Pattern == UniformPattern.Pinstripe)
                for (int i = 0; i < 9; i++) Box(vh, softTrim, .325f + .043f*i, .15f, .330f + .043f*i, .845f);
            if (_design.Pattern == UniformPattern.SidePanel)
            {
                Poly(vh, trim, V(.265f,.14f), V(.30f,.14f), V(.323f,.69f), V(.289f,.69f));
                Poly(vh, trim, V(.735f,.14f), V(.70f,.14f), V(.677f,.69f), V(.711f,.69f));
            }

            // Folded hem, collar and front closure.
            Box(vh, seam, .265f,.14f,.735f,.151f);
            Poly(vh, trim, V(.395f,.85f), V(.605f,.85f), V(.575f,.791f), V(.425f,.791f));
            Poly(vh, shade, V(.423f,.85f), V(.577f,.85f), V(.555f,.81f), V(.445f,.81f));
            if (!_back)
            {
                Poly(vh, trim, V(.425f,.80f), V(.448f,.805f), V(.50f,.742f), V(.552f,.805f), V(.575f,.80f), V(.50f,.707f));
                Box(vh, seam, .495f,.15f,.505f,.715f);
                for (int i = 0; i < 6; i++) Box(vh, shade, .497f,.20f + .085f*i,.503f,.206f + .085f*i);
            }
            else Box(vh, seam, .335f,.76f,.665f,.769f);
        }
    }
}
