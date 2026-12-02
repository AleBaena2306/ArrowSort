using UnityEngine;

namespace ArrowSort
{
    // Ajustes del juego que no son del núcleo (Assets/ArrowSort/Resources/ArrowSortConfig). Lo crea
    // ARROW SORT > Setup > Configurar proyecto. Las reglas del puzle (reserva, corazones, cargas) irán en CoreRules.
    [CreateAssetMenu(menuName = "Arrow Sort/Config", fileName = "ArrowSortConfig")]
    public class ArrowSortConfig : ScriptableObject
    {
        [Tooltip("Web: anuncios de prueba de AdSense (H5 Games Ads) en lugar de reales")]
        public bool webTestAds = true;

        [Tooltip("Choques permitidos por nivel (0 = sin penalización, como el prototipo)")]
        public int hearts = 0;

        [Tooltip("Deshacer gratuitos por nivel")]
        public int undosPerLevel = 3;

        [Tooltip("«+1 reserva» por nivel (anuncio bonificado)")]
        public int extraSlotsPerLevel = 1;

        private static ArrowSortConfig cached;

        public static ArrowSortConfig Load()
        {
            if (cached == null) cached = Resources.Load<ArrowSortConfig>("ArrowSortConfig");
            if (cached == null) cached = CreateInstance<ArrowSortConfig>();
            return cached;
        }
    }
}
