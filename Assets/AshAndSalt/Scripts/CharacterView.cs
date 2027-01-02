using UnityEngine;

namespace AshAndSalt
{
    /// <summary>
    /// Shows an animated model from Resources/Characters. To swap in a better model later, replace the files there
    /// and keep the same animation names.
    /// </summary>
    public class CharacterView : MonoBehaviour
    {
        const float ExpectedHeight = 1.75f;

        Animation anim;
        Material[] materials;
        string loop;
        float loopSpeed = 1, onceLeft;
        bool holding;

        /// <returns>Null if the model is missing, so the caller can keep its capsule.</returns>
        public static CharacterView Create(string character, Transform parent, Material baseMaterial, float scale = 1)
        {
            var prefab = Resources.Load<GameObject>("Characters/" + character);
            if (prefab == null) return null;

            GameObject model = Instantiate(prefab, parent, false);
            var animation = model.GetComponentInChildren<Animation>();
            if (animation == null || animation.GetClipCount() == 0)
            {
                Debug.LogWarning($"{character} has no playable animations. Right-click its model file and choose Reimport.");
                Destroy(model);
                return null;
            }
            var view = model.AddComponent<CharacterView>();
            view.Setup(animation, baseMaterial);
            model.transform.localScale *= scale;
            return view;
        }

        void Setup(Animation animation, Material baseMaterial)
        {
            anim = animation;
            anim.playAutomatically = false;
            anim.cullingType = AnimationCullingType.AlwaysAnimate;

            var parts = GetComponentsInChildren<SkinnedMeshRenderer>();
            materials = new Material[parts.Length];
            var bounds = new Bounds();
            for (int i = 0; i < parts.Length; i++)
            {
                materials[i] = new Material(baseMaterial != null ? baseMaterial : parts[i].sharedMaterial)
                {
                    color = Color.white,
                    mainTexture = Resources.Load<Texture2D>("Characters/" + parts[i].name)
                };
                parts[i].sharedMaterial = materials[i];
                parts[i].updateWhenOffscreen = true;
                if (i == 0) bounds = parts[i].bounds; else bounds.Encapsulate(parts[i].bounds);
            }

            // Guard against a model exported in the wrong unit, such as centimetres.
            float height = bounds.size.y;
            if (height > 0.001f && (height < 1 || height > 3)) transform.localScale *= ExpectedHeight / height;
        }

        void OnDestroy()
        {
            if (materials == null) return;
            foreach (Material m in materials) Destroy(m);
        }

        public void Show(bool visible)
        {
            foreach (var part in GetComponentsInChildren<SkinnedMeshRenderer>()) part.enabled = visible;
        }

        public void Tint(Color colour)
        {
            foreach (Material m in materials) m.color = colour;
        }

        /// <summary>The animation to return to whenever nothing else is playing.</summary>
        public void Loop(string clip, float speed = 1)
        {
            loopSpeed = speed;
            if (loop == clip && (onceLeft > 0 || holding)) return;
            bool changed = loop != clip;
            loop = clip;
            if (onceLeft > 0 || holding) return;
            AnimationState state = Find(clip);
            if (state == null) return;
            state.wrapMode = WrapMode.Loop;
            state.speed = speed;
            if (changed || !anim.IsPlaying(state.name)) anim.CrossFade(state.name, 0.15f);
        }

        /// <summary>Plays a clip once, stretched to fit the given time.</summary>
        public void Once(string clip, float seconds, bool hold = false)
        {
            AnimationState state = Find(clip);
            if (state == null) return;
            state.wrapMode = WrapMode.ClampForever;
            state.speed = state.length / seconds;
            state.time = 0;
            anim.CrossFade(state.name, 0.06f);
            onceLeft = seconds;
            holding = hold;
        }

        /// <summary>Stops a single animation early.</summary>
        public void Release()
        {
            onceLeft = 0;
            holding = false;
            string next = loop;
            loop = null;
            if (next != null) Loop(next, loopSpeed);
        }

        void Update()
        {
            if (onceLeft <= 0) return;
            onceLeft -= Time.deltaTime;
            if (onceLeft <= 0 && !holding) Release();
        }

        public Transform Bone(string bone)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>())
                if (t.name == bone) return t;
            return transform;
        }

        AnimationState Find(string clip)
        {
            foreach (AnimationState state in anim)
                if (state.name == clip || state.name.EndsWith("|" + clip)) return state;
            return null;
        }
    }
}
