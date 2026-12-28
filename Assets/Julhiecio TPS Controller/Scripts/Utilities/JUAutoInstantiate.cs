using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using JUTPSEditor.JUHeader;
namespace JUTPS.Utilities
{
    [AddComponentMenu("JU TPS/Utilities/Auto Instantiate")]
    public class JUAutoInstantiate : MonoBehaviour
    {
        [JUHeader("Auto Instantiate Prefab")]
        public GameObject Prefab;
        public bool StartInstantiateOnAwake = true;
        public float TimeToSpawn = 2;
        public bool Repeat;
        public float RepeatingTime = 1;
        public float InstanceLifeTime = -1;

        [JUHeader("Random Options")]
        public bool SwitchToRandomInstantiate;
        public GameObject[] PrefabsToInstantiate;
        public Vector3 SpawnArea;
        public Vector3 PositionOffset;
        public bool RandomRotation = true;
        public int Quantity = 1;
        public int InstancesLimit = 32;

        [Range(0, 100)]
        public float EmptyInstantiatePorcentage = 0;
        public UnityEvent OnInstantiate;

        private List<GameObject> Spawneds = new List<GameObject>();
        private void Start()
        {
            if (StartInstantiateOnAwake == false) return;

            if (Repeat == true)
            {
                InvokeRepeating(nameof(InstantiatePrefab), TimeToSpawn, RepeatingTime);
            }
            else
            {
                Invoke(nameof(InstantiatePrefab), TimeToSpawn);
            }
        }
        public void InstantiatePrefab()
        {
            ClearEmpty();

            if (EmptyInstantiatePorcentage >= 100) return;

            if (EmptyInstantiatePorcentage > 0)
            {
                float chance = Random.Range(0f, 100f);
                if (chance < EmptyInstantiatePorcentage) return;
            }

            if (InstancesLimit > 0 && Spawneds.Count >= InstancesLimit) return;

            if (SwitchToRandomInstantiate == false)
            {
                if (!Prefab) return;

                GameObject new_instance = Instantiate(Prefab, transform.position, transform.rotation);
                if (InstanceLifeTime > 0) { Destroy(new_instance, InstanceLifeTime); }

                Spawneds.Add(new_instance);
            }
            else
            {
                if (PrefabsToInstantiate == null || PrefabsToInstantiate.Length == 0) return;

                int availableSlots = InstancesLimit > 0 ? InstancesLimit - Spawneds.Count : int.MaxValue;
                int spawnCount = Mathf.Min(Quantity, availableSlots);
                for (int i = 0; i < spawnCount; i++)
                {
                    Vector3 randomPosOnArea = transform.position;
                    randomPosOnArea.x += Random.Range(-SpawnArea.x, SpawnArea.x);
                    randomPosOnArea.y += Random.Range(-SpawnArea.y, SpawnArea.y);
                    randomPosOnArea.z += Random.Range(-SpawnArea.z, SpawnArea.z);

                    int idToInstantiate = Random.Range(0, PrefabsToInstantiate.Length);
                    GameObject prefab = PrefabsToInstantiate[idToInstantiate];

                    if (!prefab)
                    {
                        continue;
                    }

                    GameObject new_instance = Instantiate(prefab, randomPosOnArea + PositionOffset, RandomRotation ? Quaternion.Euler(0, Random.Range(0f, 360f), 0) : PrefabsToInstantiate[idToInstantiate].transform.rotation);

                    if (InstanceLifeTime > 0) { Destroy(new_instance, InstanceLifeTime); }

                    Spawneds.Add(new_instance);
                }
            }

            OnInstantiate.Invoke();
        }
        private void ClearEmpty()
        {
            Spawneds.RemoveAll(instance => instance == null);
        }
        public void SetRepeatingTime(float time)
        {
            RepeatingTime = Mathf.Max(time, 0.01f);

            if (Repeat == false || !IsInvoking(nameof(InstantiatePrefab))) return;

            CancelInvoke(nameof(InstantiatePrefab));
            InvokeRepeating(nameof(InstantiatePrefab), RepeatingTime, RepeatingTime);
        }
        public void AddTime(float time)
        {
            SetRepeatingTime(RepeatingTime + time);
        }
        public void AddQuantity(int Quantitites)
        {
            Quantity += Quantitites;
        }


        private void OnDrawGizmos()
        {
            Gizmos.DrawWireCube(transform.position + PositionOffset, SpawnArea * 2);
        }
    }
}