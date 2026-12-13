using System.Collections;
using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// A d6 built from code that tumbles, bounces and lands on a number chosen beforehand.
    /// GameManager adds it automatically.
    /// </summary>
    public class DiceRoller : MonoBehaviour
    {
        public float rollTime = 1.3f;
        public float holdTime = 0.9f;

        public bool IsRolling { get; private set; }

        // Index 0 = face "1". Opposite faces add up to 7.
        static readonly Vector3[] Faces =
        {
            Vector3.up, Vector3.forward, Vector3.right, Vector3.left, Vector3.back, Vector3.down
        };

        public void Roll(int result, Vector3 landing, float size, Color colour, System.Action finished)
        {
            if (!IsRolling) StartCoroutine(Animate(result, landing, size, colour, finished));
        }

        IEnumerator Animate(int result, Vector3 landing, float size, Color colour, System.Action finished)
        {
            IsRolling = true;
            var die = BuildDie(size, colour);

            Vector3 rest = landing + Vector3.up * (size * 0.5f);
            Vector3 from = rest + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f)) * size;

            // The final pose has the rolled face pointing up.
            Quaternion final = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
                             * Quaternion.FromToRotation(Faces[result - 1], Vector3.up);
            Vector3 axis = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.3f, 0.3f), 1f).normalized;

            for (float time = 0f; time < rollTime; time += Time.deltaTime)
            {
                float t = time / rollTime;
                float left = 1f - t;
                float bounce = Mathf.Abs(Mathf.Cos(t * Mathf.PI * 2.5f)) * left * size * 5f;

                die.position = Vector3.Lerp(from, rest, 1f - left * left) + Vector3.up * bounce;
                die.rotation = Quaternion.AngleAxis(1080f * left * left, axis) * final;
                yield return null;
            }

            die.SetPositionAndRotation(rest, final);
            yield return new WaitForSeconds(holdTime);

            Destroy(die.gameObject);
            IsRolling = false;
            finished?.Invoke();
        }

        Transform BuildDie(float size, Color colour)
        {
            var die = MakePart(PrimitiveType.Cube, null, colour);
            die.name = "Die";
            die.localScale = Vector3.one * size;

            for (int i = 0; i < Faces.Length; i++)
            {
                Vector3 n = Faces[i];
                Vector3 a = new Vector3(n.y, n.z, n.x);   // the two directions across this face
                Vector3 b = Vector3.Cross(n, a);

                foreach (var p in Pips(i + 1))
                {
                    var pip = MakePart(PrimitiveType.Sphere, die, Color.white);
                    pip.localPosition = n * 0.5f + (a * p.x + b * p.y) * 0.27f;
                    var flat = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                    pip.localScale = Vector3.one * 0.18f - flat * 0.14f;
                }
            }
            return die;
        }

        static Material baseMaterial;

        static Transform MakePart(PrimitiveType type, Transform parent, Color colour)
        {
            // A material inside a Resources folder is always included in builds, along with its shader.
            if (baseMaterial == null) baseMaterial = Resources.Load<Material>("DiceMaterial");

            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());          // so it never blocks tile clicks
            var renderer = go.GetComponent<Renderer>();
            if (baseMaterial != null) renderer.material = baseMaterial;
            else Debug.LogError("Create a material called DiceMaterial in Assets/Resources.");
            renderer.material.color = colour;
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static Vector2[] Pips(int number)
        {
            Vector2 c = Vector2.zero, tl = new Vector2(-1, 1), tr = new Vector2(1, 1),
                    bl = new Vector2(-1, -1), br = new Vector2(1, -1),
                    ml = new Vector2(-1, 0), mr = new Vector2(1, 0);
            switch (number)
            {
                case 1: return new[] { c };
                case 2: return new[] { tl, br };
                case 3: return new[] { tl, c, br };
                case 4: return new[] { tl, tr, bl, br };
                case 5: return new[] { tl, tr, c, bl, br };
                default: return new[] { tl, tr, ml, mr, bl, br };
            }
        }
    }
}