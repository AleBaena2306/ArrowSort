using UnityEngine;

namespace ArrowSort
{
    // Sonidos provisionales generados por código (los mismos tonos que el prototipo). Se sustituirán por sonidos de
    // arena reales elegidos en una página de audición (GDD, sección 10).
    public sealed class Sfx : MonoBehaviour
    {
        public enum Wave { Sine, Triangle, Square }

        private const float BaseFreq = 440f;
        private AudioClip[] clips;
        private AudioSource[] sources;
        private int next;
        public static bool Muted;

        public static Sfx Create(Transform parent)
        {
            var go = new GameObject("Sfx");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<Sfx>();
            s.clips = new[] { MakeClip(Wave.Sine), MakeClip(Wave.Triangle), MakeClip(Wave.Square) };
            s.sources = new AudioSource[10];
            for (int i = 0; i < s.sources.Length; i++)
            {
                s.sources[i] = go.AddComponent<AudioSource>();
                s.sources[i].playOnAwake = false;
            }
            return s;
        }

        // Tono de frecuencia f; duración aproximada d (la envolvente de la muestra es fija y se corta con el volumen)
        public void Play(float freq, float duration, Wave wave = Wave.Sine, float volume = 1f)
        {
            if (Muted) return;
            var src = sources[next];
            next = (next + 1) % sources.Length;
            src.Stop();
            src.clip = clips[(int)wave];
            src.pitch = Mathf.Clamp(freq / BaseFreq, 0.1f, 3f);
            src.volume = volume * Mathf.Clamp(duration / 0.15f, 0.5f, 1.2f) * 0.6f;
            src.Play();
        }

        private static AudioClip MakeClip(Wave wave)
        {
            const int rate = 44100;
            const float len = 0.3f;
            int n = (int)(rate * len);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float ph = (t * BaseFreq) % 1f;
                float v = wave == Wave.Sine ? Mathf.Sin(ph * Mathf.PI * 2)
                        : wave == Wave.Triangle ? 1f - 4f * Mathf.Abs(ph - 0.5f)
                        : (ph < 0.5f ? 1f : -1f) * 0.5f;
                float env = Mathf.Exp(-t * 18f) * Mathf.Clamp01(i / 60f);   // ataque corto y caída exponencial
                data[i] = v * env * 0.5f;
            }
            var clip = AudioClip.Create("tone_" + wave, n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
