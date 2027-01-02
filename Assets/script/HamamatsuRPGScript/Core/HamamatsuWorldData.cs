using System;
using UnityEngine;

namespace HamamatsuRPG
{
    [Serializable]
    public struct HamamatsuLandmark
    {
        public string name;
        public string district;
        public string shortPin;
        public Vector3 worldPosition;
        public float realElevMeters;
    }

    public class HamamatsuWorldData : MonoBehaviour
    {
        public static HamamatsuWorldData Instance { get; private set; }

        [Header("実測マップ境界（Unity ワールドXZ座標・1単位=1m）")]
        [SerializeField] private float minX = -1298f;
        [SerializeField] private float maxX = 1143f;
        [SerializeField] private float minZ = -827f;
        [SerializeField] private float maxZ = 705f;
        [SerializeField] private float elevOffsetMeters = 6.0f;

        [Header("主要ランドマーク")]
        [SerializeField] private HamamatsuLandmark[] landmarks;

        public float MinX => minX;
        public float MaxX => maxX;
        public float MinZ => minZ;
        public float MaxZ => maxZ;
        public float ElevOffsetMeters => elevOffsetMeters;
        public HamamatsuLandmark[] Landmarks => landmarks;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Configure(float x0, float x1, float z0, float z1, float elevOff, HamamatsuLandmark[] list)
        {
            minX = x0;
            maxX = x1;
            minZ = z0;
            maxZ = z1;
            elevOffsetMeters = elevOff;
            landmarks = list;
        }

        public Vector2 WorldToNormalizedMapUV(Vector3 pos)
        {
            float u = Mathf.InverseLerp(minX, maxX, pos.x);
            float v = Mathf.InverseLerp(minZ, maxZ, pos.z);
            return new Vector2(Mathf.Clamp01(u), Mathf.Clamp01(v));
        }

        public float GetRealElevationMeters(Vector3 pos)
        {
            return pos.y + elevOffsetMeters;
        }

        public string GetCurrentDistrictName(Vector3 pos)
        {
            if (landmarks != null && landmarks.Length > 0)
            {
                float bestDist = float.MaxValue;
                int bestIdx = -1;
                for (int i = 0; i < landmarks.Length; i++)
                {
                    float d = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(landmarks[i].worldPosition.x, landmarks[i].worldPosition.z));
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestIdx = i;
                    }
                }
                if (bestIdx >= 0 && bestDist < 195f)
                {
                    return landmarks[bestIdx].district;
                }
            }

            // 標高と方角から浜松市半田山周辺のリアルな地区名を返す
            float realElev = GetRealElevationMeters(pos);
            if (pos.x > 520f && realElev < 26f) return "半田町・染地川沿いの低地";
            if (pos.x > 260f && realElev >= 26f && realElev < 46f) return "半田山・医大の坂（崖線斜面）";
            if (pos.x < -760f) return "東三方町・DCM周辺";
            if (pos.x < -360f) return "三方原・浜工高通り";
            if (pos.z > 280f) return "半田山5丁目・環状線沿い";
            if (pos.z < -260f) return "半田山1丁目・医大周辺";
            return "半田山3丁目・日体高周辺";
        }
    }
}
