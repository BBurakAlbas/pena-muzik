using UnityEngine;

namespace Riff
{
    // Bir mağaza seviyesinin sahnedeki düzeni. Standlar, köşeler, kasa ve gece ışıkları
    // hiyerarşiden otomatik toplanır: sahnede stand eklemek/silmek kapasiteyi değiştirir.
    public class StoreLevel : MonoBehaviour
    {
        public string displayName = "Garaj Dükkânı";
        [Tooltip("İç alan: genişlik (X) ve derinlik (Z). Kapı z=0'da, arka duvar z=derinlikte.")]
        public Vector2 size = new(12, 9);

        [Header("Yükseltmeyle açılan gruplar")]
        public GameObject stage;
        public GameObject coffee;
        [Tooltip("Dekor seviyeleri 1-3")] public GameObject[] decor = new GameObject[3];

        [Header("Noktalar")]
        public Transform playerStart;
        public Transform doorIn, doorOut, spawnLeft, spawnRight, guardHome, stagePoint;
        public TextMesh openSign;

        [Header("Otomatik toplanır")]
        public Counter counter;
        public Stand[] stands;
        public Booth[] booths;
        public Light[] nightLights;

        // Adı "NightLight" ile başlayan ışıklar akşam yanar.
        public void Collect()
        {
            stands = GetComponentsInChildren<Stand>(true);
            booths = GetComponentsInChildren<Booth>(true);
            counter = GetComponentInChildren<Counter>(true);
            nightLights = System.Array.FindAll(GetComponentsInChildren<Light>(true), l => l.name.StartsWith("NightLight"));
        }
    }
}
