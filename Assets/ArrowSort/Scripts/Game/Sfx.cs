using UnityEngine;

namespace ArrowSort
{
    // Sonidos: muestras de Kenney (CC0, Resources/Kenney/Audio) y, como reserva, tonos generados por código.
    // Música de fondo en bucle (Kenney Music Loops). La lista definitiva la puede cambiar Alejandro.
    public sealed class Sfx : MonoBehaviour
    {
        public enum Wave { Sine, Triangle, Square }

        private const float BaseFreq = 440f;
        private AudioClip[] clips;
        private AudioSource[] sources;
        private int next;
        public static bool Muted;

        private readonly System.Collections.Generic.Dictionary<string, AudioClip> samples = new System.Collections.Generic.Dictionary<string, AudioClip>();
        private AudioSource music;
        private static readonly string[] Grains = { "footstep_snow_000", "footstep_snow_001", "footstep_snow_002" };

        private AudioClip Sample(string name)
        {
            if (!samples.TryGetValue(name, out var c)) { c = Resources.Load<AudioClip>("Kenney/Audio/" + name); samples[name] = c; }
            return c;
        }

        // Muestra de Kenney; si no existe, no suena nada
        public void Clip(string name, float volume = 1f, float pitch = 1f)
        {
            if (Muted) return;
            var clip = Sample(name);
            if (clip == null) return;
            var src = sources[next];
            next = (next + 1) % sources.Length;
            src.Stop();
            src.clip = clip;
            src.pitch = pitch;
            src.volume = volume;
            src.Play();
        }

        public void Click() => Clip("select_003", 0.6f);

        // Grano de arena al llegar al cuadro: crujido con tono que sube con la fila
        public void Grain(int k) => Clip(Grains[Random.Range(0, Grains.Length)], 0.32f, 1.25f + Mathf.Min(k, 12) * 0.035f + Random.Range(-0.05f, 0.05f));

        public void StartMusic(string name = "music_farm_frolics", float volume = 0.28f)
        {
            var clip = Sample(name);
            if (clip == null) return;
            if (music == null) { music = gameObject.AddComponent<AudioSource>(); music.loop = true; music.playOnAwake = false; }
            music.clip = clip; music.volume = volume;
            music.mute = Muted;
            music.Play();
        }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            if (music != null) music.mute = muted;
        }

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
