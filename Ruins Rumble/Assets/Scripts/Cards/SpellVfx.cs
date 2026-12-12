using System.Collections;
using UnityEngine;

namespace RuinsRumble
{
    /// <summary>
    /// Plays the visual and sound for a spell. If the card has its own VFX prefab that is used,
    /// otherwise a simple particle effect is built from code based on the effect type.
    /// Assumes the board is flat, with world Y pointing up.
    /// </summary>
    public class SpellVfx : MonoBehaviour
    {
        [Tooltip("Optional. Drag a particle material here if the built-in effects look pink or invisible.")]
        public Material particleMaterial;

        [Tooltip("How long a card's custom VFX prefab stays in the scene.")]
        public float prefabLifetime = 3f;

        [Header("Falling spells")]
        [Tooltip("How high above the target it spawns, in board squares.")]
        public float dropHeight = 3f;
        [Tooltip("Seconds from spawning to hitting.")]
        public float fallTime = 0.6f;

        Material fallbackMaterial;
        AudioSource audioSource;

        /// <summary>Seconds between casting and the hit. 0 for spells with nothing falling.</summary>
        public float ImpactDelay(SpellCardData spell) => spell.fallingPrefab != null ? fallTime : 0f;

        public void PlaySound(SpellCardData spell)
        {
            if (spell.castSound != null) StartCoroutine(SoundAtImpact(spell));
        }

        IEnumerator SoundAtImpact(SpellCardData spell)
        {
            yield return new WaitForSeconds(ImpactDelay(spell));
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.spatialBlend = 0f;   // 2D, so camera distance doesn't matter
            }
            audioSource.PlayOneShot(spell.castSound);
        }

        public void Play(SpellCardData spell, Bounds target, float tileSize)
        {
            if (spell.fallingPrefab != null) StartCoroutine(Drop(spell, target, tileSize));
            else Impact(spell, target, tileSize);
        }

        IEnumerator Drop(SpellCardData spell, Bounds target, float tileSize)
        {
            Vector3 end = target.center;
            Vector3 start = end + Vector3.up * (dropHeight * tileSize);
            var falling = Instantiate(spell.fallingPrefab, start, spell.fallingPrefab.transform.rotation);

            // Stop physics moving it, and stop it blocking clicks on the board.
            foreach (var body in falling.GetComponentsInChildren<Rigidbody>()) body.isKinematic = true;
            foreach (var col in falling.GetComponentsInChildren<Collider>()) col.enabled = false;

            for (float time = 0f; time < fallTime; time += Time.deltaTime)
            {
                float k = time / fallTime;
                falling.transform.position = Vector3.Lerp(start, end, k * k);   // speeds up as it falls
                yield return null;
            }

            Destroy(falling);
            Impact(spell, target, tileSize);
        }

        void Impact(SpellCardData spell, Bounds target, float tileSize)
        {
            Vector3 centre = target.center;
            Vector3 feet = new Vector3(centre.x, target.min.y, centre.z);

            if (spell.vfxPrefab != null)
            {
                var fx = Instantiate(spell.vfxPrefab, feet, spell.vfxPrefab.transform.rotation);
                Destroy(fx, prefabLifetime);
                return;
            }

            float t = tileSize;
            switch (spell.effect)
            {
                case SpellEffect.Damage:   // fast orange explosion that falls away
                    float big = spell.radius > 0 ? 1.8f : 1f;   // splash spells (Super Fireball) look bigger
                    Burst(centre, new Color(1f, 0.4f, 0.05f), (int)(60 * big), ParticleSystemShapeType.Sphere,
                          0.1f * t, 2f * t * big, 0.15f * t * big, 0.6f, 0.3f * t);
                    break;
                case SpellEffect.Shield:   // blue bubble around the piece
                    Burst(centre, new Color(0.3f, 0.7f, 1f), 150, ParticleSystemShapeType.Sphere,
                          0.4f * t, 0f, 0.09f * t, 1.2f, 0f);
                    break;
                case SpellEffect.Heal:     // green sparkles rising from the feet
                    Burst(feet, new Color(0.3f, 1f, 0.4f), 40, ParticleSystemShapeType.Circle,
                          0.3f * t, 0.05f * t, 0.1f * t, 1.2f, -0.12f * t);
                    break;
                case SpellEffect.Sleep:    // slow purple motes drifting up from the head
                    Burst(centre + Vector3.up * target.extents.y, new Color(0.65f, 0.4f, 1f), 18,
                          ParticleSystemShapeType.Circle,
                          0.2f * t, 0.05f * t, 0.14f * t, 2f, -0.03f * t);
                    break;
            }
        }

        void Burst(Vector3 position, Color colour, int count, ParticleSystemShapeType shapeType,
                   float radius, float speed, float size, float life, float gravity)
        {
            var go = new GameObject("SpellBurst");
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(-90f, 0f, 0f));

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.1f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.5f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
            main.startColor = colour;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = shapeType;
            shape.radius = radius;
            shape.radiusThickness = 0f;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
            var overLife = ps.colorOverLifetime;
            overLife.enabled = true;
            overLife.color = fade;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = GetMaterial();
            ps.Play();
        }

        Material GetMaterial()
        {
            if (particleMaterial != null) return particleMaterial;
            if (fallbackMaterial != null) return fallbackMaterial;

            // A soft round dot, so particles aren't hard squares.
            const int res = 32;
            var tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var mid = new Vector2(res - 1, res - 1) * 0.5f;
            for (int x = 0; x < res; x++)
                for (int y = 0; y < res; y++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), mid) / (res * 0.5f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - d) * 2f)));
                }
            tex.Apply();

            fallbackMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
            return fallbackMaterial;
        }
    }
}