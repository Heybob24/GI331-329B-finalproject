using System.Collections.Generic;
using UnityEngine;

namespace DreamDungeon
{
    public sealed class DamageNumber : MonoBehaviour
    {
        private const int MaxPoolSize = 64;
        private static readonly Stack<DamageNumber> Pool = new Stack<DamageNumber>(MaxPoolSize);
        private static Font cachedBuiltinFont;

        private TextMesh textMesh;
        private MeshRenderer meshRenderer;
        private float lifeTime = 0.85f;
        private float elapsed;
        private Vector3 velocity;
        private Color startColor;
        private bool isPooled;

        public static int PooledCount => Pool.Count;

        public static void ClearPool()
        {
            while (Pool.Count > 0)
            {
                DamageNumber item = Pool.Pop();
                if (item != null)
                {
                    Destroy(item.gameObject);
                }
            }
        }

        public static DamageNumber Spawn(Vector3 position, string text, Color color, float size = 0.038f)
        {
            DamageNumber comp = null;
            while (Pool.Count > 0 && comp == null)
            {
                DamageNumber candidate = Pool.Pop();
                if (candidate != null && candidate.gameObject != null)
                {
                    comp = candidate;
                }
            }

            if (comp == null)
            {
                GameObject go = new GameObject("DamageNumber");
                comp = go.AddComponent<DamageNumber>();
            }

            comp.isPooled = false;
            comp.transform.position = position + new Vector3(Random.Range(-0.08f, 0.08f), 0.22f, -0.5f);
            comp.gameObject.SetActive(true);
            comp.Init(text, color, size);
            return comp;
        }

        public void Init(string text, Color color, float size)
        {
            if (textMesh == null)
            {
                textMesh = GetComponent<TextMesh>();
                if (textMesh == null)
                {
                    textMesh = gameObject.AddComponent<TextMesh>();
                }
                textMesh.fontSize = 32;
                textMesh.anchor = TextAnchor.MiddleCenter;
                textMesh.alignment = TextAlignment.Center;
                textMesh.fontStyle = FontStyle.Bold;
                if (cachedBuiltinFont == null)
                {
                    cachedBuiltinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                textMesh.font = cachedBuiltinFont;
            }

            if (meshRenderer == null)
            {
                meshRenderer = GetComponent<MeshRenderer>();
                if (meshRenderer != null)
                {
                    meshRenderer.sortingOrder = 25;
                }
            }

            elapsed = 0f;
            lifeTime = 0.85f;
            startColor = color;
            textMesh.text = text;
            textMesh.characterSize = size;
            textMesh.color = color;
            velocity = new Vector3(Random.Range(-0.15f, 0.15f), 1.15f, 0f);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            transform.position += velocity * dt;
            velocity.y = Mathf.Max(0.2f, velocity.y - dt * 0.9f);

            if (textMesh != null)
            {
                float alpha = Mathf.Clamp01(1f - (elapsed / lifeTime));
                Color c = startColor;
                c.a = alpha;
                textMesh.color = c;
            }

            if (elapsed >= lifeTime)
            {
                ReleaseToPool();
            }
        }

        public void ReleaseToPool()
        {
            if (isPooled) return;
            elapsed = 0f;
            velocity = Vector3.zero;
            if (Pool.Count < MaxPoolSize)
            {
                isPooled = true;
                gameObject.SetActive(false);
                Pool.Push(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}
