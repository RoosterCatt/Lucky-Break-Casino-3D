using UnityEngine;

namespace Lbc
{
    /// <summary>Small things people hold or lose, made of simple shapes.</summary>
    internal static class Things
    {
        private static GameObject Part(Transform t, PrimitiveType kind, Vector3 at, Vector3 size, string colour, Quaternion? turn = null) { var g = GameObject.CreatePrimitive(kind); Object.Destroy(g.GetComponent<Collider>()); g.transform.SetParent(t, false); g.transform.localPosition = at; g.transform.localScale = size; g.transform.localRotation = turn ?? Quaternion.identity; var m = new Material(Kit.Shader); m.SetColor("_BaseColor", Pal.Hex(colour)); g.GetComponent<MeshRenderer>().sharedMaterial = m; return g; }
        public static GameObject Make(string kind)
        {
            var g = new GameObject(kind); var t = g.transform; const PrimitiveType box = PrimitiveType.Cube, ball = PrimitiveType.Sphere, tube = PrimitiveType.Cylinder; switch (kind)
            {
                case "bat": Part(t, tube, new Vector3(0, 0, -.13f), new Vector3(.045f, .012f, .045f), "#6B4322", Quaternion.Euler(90, 0, 0)); Part(t, tube, new Vector3(0, 0, .05f), new Vector3(.03f, .18f, .03f), "#C9975A", Quaternion.Euler(90, 0, 0)); Part(t, tube, new Vector3(0, 0, .3f), new Vector3(.046f, .1f, .046f), "#D3A469", Quaternion.Euler(90, 0, 0)); Part(t, tube, new Vector3(0, 0, .52f), new Vector3(.062f, .14f, .062f), "#D9AD72", Quaternion.Euler(90, 0, 0)); Part(t, ball, new Vector3(0, 0, .655f), new Vector3(.062f, .062f, .045f), "#D9AD72"); break;
                case "wallet": Part(t, box, new Vector3(0, .012f, 0), new Vector3(.12f, .022f, .095f), "#5A3216"); Part(t, box, new Vector3(0, .012f, .004f), new Vector3(.112f, .014f, .096f), "#D9CFA8"); break;
                case "phone": Part(t, box, new Vector3(0, .008f, 0), new Vector3(.075f, .012f, .15f), "#15161B"); Part(t, box, new Vector3(0, .0145f, 0), new Vector3(.066f, .002f, .135f), "#7FD4F0"); break;
                case "book": Part(t, box, new Vector3(0, 0, .03f), new Vector3(.15f, .2f, .02f), "#7A2A22"); Part(t, box, new Vector3(.006f, 0, .03f), new Vector3(.145f, .188f, .016f), "#EFE6CF"); break;
                case "toy": Part(t, ball, new Vector3(0, .03f, .02f), new Vector3(.08f, .06f, .11f), "#F2C230"); Part(t, ball, new Vector3(0, .078f, .058f), Vector3.one * .045f, "#F2C230"); Part(t, box, new Vector3(0, .074f, .088f), new Vector3(.02f, .008f, .026f), "#E07A1F"); break;
                case "bag": Part(t, box, new Vector3(0, -.16f, 0), new Vector3(.3f, .24f, .18f), "#3A4A66"); Part(t, box, new Vector3(0, -.02f, 0), new Vector3(.12f, .012f, .02f), "#2B2B30"); break;
                case "camera": Part(t, box, new Vector3(0, .06f, .05f), new Vector3(.11f, .12f, .2f), "#1C1C20"); Part(t, tube, new Vector3(0, .06f, .19f), new Vector3(.08f, .05f, .08f), "#0C0C0E", Quaternion.Euler(90, 0, 0)); Part(t, ball, new Vector3(.04f, .13f, -.02f), Vector3.one * .018f, "#E02020"); break;
                case "ring": Part(t, box, new Vector3(0, .02f, .03f), new Vector3(.05f, .035f, .05f), "#6B1326"); Part(t, ball, new Vector3(0, .045f, .03f), Vector3.one * .016f, "#E8F4FF"); break;
                case "envelope": Part(t, box, new Vector3(0, 0, .04f), new Vector3(.19f, .11f, .006f), "#F1EAD6"); Part(t, ball, new Vector3(0, 0, .044f), new Vector3(.022f, .022f, .008f), "#8C1420"); break;
                case "bird": Part(t, ball, Vector3.zero, new Vector3(.13f, .12f, .26f), "#8D95A1"); Part(t, ball, new Vector3(0, .07f, .13f), Vector3.one * .08f, "#5C6E72"); Part(t, box, new Vector3(0, .06f, .185f), new Vector3(.012f, .012f, .035f), "#D9A441"); Part(t, box, new Vector3(0, 0, -.17f), new Vector3(.07f, .012f, .11f), "#5A616B"); for (int i = -1; i <= 1; i += 2) { var w = new GameObject(i < 0 ? "wing l" : "wing r").transform; w.SetParent(t, false); w.localPosition = new Vector3(i * .05f, .03f, 0); Part(w, box, new Vector3(i * .13f, 0, -.01f), new Vector3(.26f, .012f, .14f), "#A7AEB8"); } break;
            }
            return g;
        }
    }
}
