using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GCCD.Dts
{
    public sealed class ZombieVisual : MonoBehaviour
    {
        const float FallSeconds = .55f;
        GameObject model;
        Transform head, headHitbox;
        AnimationClip movement, death;
        Vector3 anchor;
        Quaternion rotation;
        double born, deadAt = -1;
        float animationSpeed, groundOffset;
        bool settled;
        readonly List<(CapsuleCollider Collider, Transform Start, Transform End)> limbs = new();

        public bool IsDead => deadAt >= 0;
        internal bool IsSettled => settled;
        public Vector3 HeadPosition => head ? head.position + Vector3.up * .08f : transform.position + Vector3.up * 1.72f;

        public void Initialize(Material material, double time, float speed, int variation)
        {
            var prefab = Resources.Load<GameObject>("Defense/Zombie/walk");
            movement = LoadAnimation("Defense/Zombie/fury") ?? LoadAnimation("Defense/Zombie/walk");
            death = LoadAnimation("Defense/Zombie/dead");
            if (!prefab || !movement || !death) throw new InvalidOperationException("Zombie mesh/animation asset missing.");

            model = Instantiate(prefab, transform);
            model.name = "Pixelhouse animated zombie";
            foreach (var animation in model.GetComponentsInChildren<Animation>())
            {
                animation.Stop();
                animation.enabled = false;
            }

            movement.SampleAnimation(model, 0);
            model.transform.localRotation = Quaternion.Euler(0, -90, 0) * model.transform.localRotation;
            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_Color", Color.Lerp(new Color(.86f,.91f,.82f), new Color(.72f,.77f,.74f), (variation % 3) / 2f));
            foreach (var renderer in renderers)
            {
                renderer.sharedMaterial = material;
                renderer.SetPropertyBlock(properties);
                bounds.Encapsulate(renderer.bounds);
            }

            float scale = 1.9f / Mathf.Max(.1f, bounds.size.y);
            model.transform.localScale *= scale;
            model.transform.localPosition -= new Vector3(bounds.center.x - transform.position.x,
                bounds.min.y - transform.position.y, bounds.center.z - transform.position.z) * scale;
            anchor = model.transform.localPosition;
            rotation = model.transform.localRotation;
            born = time;
            animationSpeed = Mathf.Clamp(speed / 2.4f, 1, 2.8f);
        }

        static AnimationClip LoadAnimation(string resource) =>
            Resources.LoadAll<AnimationClip>(resource).FirstOrDefault(clip => !clip.name.StartsWith("__preview__"));

        public Collider[] CreateHitboxes()
        {
            var bones = model.GetComponentsInChildren<Transform>();
            head = bones.FirstOrDefault(b => b.name == "Bip01 Head");
            var torso = gameObject.AddComponent<CapsuleCollider>();
            torso.center = new Vector3(0, 1.05f, 0);
            torso.height = 1.04f;
            torso.radius = .29f;

            var headObject = new GameObject("Zombie head hitbox");
            headObject.transform.SetParent(transform, false);
            var headCollider = headObject.AddComponent<SphereCollider>();
            headCollider.radius = .21f;
            headHitbox = headObject.transform;

            foreach (string side in new[] { "L", "R" })
            {
                AddLimb(bones, side, "UpperArm", "Forearm", .09f);
                AddLimb(bones, side, "Forearm", "Hand", .085f);
                AddLimb(bones, side, "Hand", "Finger2Nub", .065f);
                AddLimb(bones, side, "Thigh", "Calf", .14f);
                AddLimb(bones, side, "Calf", "Foot", .11f);
                AddLimb(bones, side, "Foot", "Toe0Nub", .10f);
            }

            UpdateHitboxes();
            return GetComponentsInChildren<Collider>();
        }

        void AddLimb(Transform[] bones, string side, string startName, string endName, float radius)
        {
            var start = bones.FirstOrDefault(b => b.name == $"Bip01 {side} {startName}");
            var end = bones.FirstOrDefault(b => b.name == $"Bip01 {side} {endName}");
            if (!start || !end) return;
            var hitbox = new GameObject($"Zombie {side} {startName} hitbox");
            hitbox.transform.SetParent(transform, false);
            var segment = hitbox.AddComponent<CapsuleCollider>();
            segment.radius = radius;
            limbs.Add((segment, start, end));
        }

        void UpdateHitboxes()
        {
            headHitbox.position = HeadPosition;
            foreach (var (collider, start, end) in limbs)
            {
                Vector3 axis = end.position - start.position;
                collider.height = axis.magnitude + 2 * collider.radius;
                collider.transform.SetPositionAndRotation((start.position + end.position) / 2,
                    Quaternion.FromToRotation(Vector3.up, axis));
            }
        }

        public void Die(double time, float groundHeight)
        {
            deadAt = time;
            SampleDeath(1f, 0);
            float lowest = float.PositiveInfinity;
            var snapshot = new Mesh();
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                // Bake in unscaled renderer space. TransformPoint then applies the model scale once.
                skin.BakeMesh(snapshot, useScale: true);
                foreach (var vertex in snapshot.vertices)
                    lowest = Mathf.Min(lowest, skin.transform.TransformPoint(vertex).y);
            }
            Destroy(snapshot);
            groundOffset = float.IsPositiveInfinity(lowest) ? 0 : groundHeight - lowest + .004f;
            SampleDeath(0, 0);
        }

        void SampleDeath(float progress, float offset)
        {
            death.SampleAnimation(model, progress * death.length);
            model.transform.localPosition = anchor + Vector3.up * offset;
            model.transform.localRotation = rotation;
        }

        public void Present(double time)
        {
            if (IsDead)
            {
                if (settled) return;
                float progress = Mathf.Clamp01((float)(time - deadAt) / FallSeconds);
                SampleDeath(progress, groundOffset * Mathf.SmoothStep(0, 1, progress));
                settled = progress >= 1;
                return;
            }

            movement.SampleAnimation(model, (float)((time - born) * animationSpeed) % movement.length);
            model.transform.localPosition = anchor;
            model.transform.localRotation = rotation;
            UpdateHitboxes();
        }

        public bool CorpseExpired(double time) => IsDead && time - deadAt > 5;
    }
}
