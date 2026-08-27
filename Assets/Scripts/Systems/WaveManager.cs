using UnityEngine;
using System.Collections;
using System.Collections.Generic;

namespace EmberWatch
{
    /// <summary>
    /// 波次管理器：夜晚开始时按 LevelConfig.waves 沿路径生成敌人。
    /// 对应《系统设计补充GDD》§2 胜负态 + 数值平衡表 E。
    /// </summary>
    public class WaveManager : MonoBehaviour
    {
        LevelConfig cfg;
        public List<Enemy> activeEnemies = new List<Enemy>();
        bool running;
        int wavesDone;

        public void StartNight(LevelConfig c)
        {
            cfg = c;
            running = true;
            wavesDone = 0;
            StartCoroutine(RunWaves());
        }

        IEnumerator RunWaves()
        {
            foreach (var wave in cfg.waves)
            {
                foreach (var group in wave.groups)
                {
                    for (int i = 0; i < group.count; i++)
                    {
                        Spawn(group.enemy, wave.pathIndex);
                        yield return new WaitForSeconds(group.spacing);
                    }
                }
                wavesDone++;
                yield return new WaitForSeconds(wave.delayAfter);
            }
            running = false;
            GameManager.Instance.OnAllWavesCleared();
        }

        void Spawn(EnemyData data, int pathIndex)
        {
            // LevelConfigFactory 把 template 设成了 inactive 当 prefab 用，而 Unity 的 Instantiate
            // 会继承源 GameObject 的 activeSelf。所以克隆出来默认是关着的——MeshRenderer 不画、
            // Update 不跑、FindObjectsByType 也跳过。必须显式激活一次。
            var go = Instantiate(data.prefab, PathStart(pathIndex), Quaternion.identity);
            go.SetActive(true);
            var e = go.GetComponent<Enemy>();
            if (e != null) e.Setup(data, PathPoints(pathIndex));
            activeEnemies.Add(e);
        }

        /// <summary>裁剪已死/已销毁的敌人引用，避免塔 Targeting/AoE 访问失效对象（建造陷阱卡死的根因）。</summary>
        public void PruneDead()
        {
            activeEnemies.RemoveAll(e => e == null || e.dead);
        }

        Vector3 PathStart(int idx) => (idx == 1 && cfg.pathB.Count > 0) ? ToV3(cfg.pathB[0]) : ToV3(cfg.pathA[0]);

        List<Vector3> PathPoints(int idx)
        {
            var src = (idx == 1 && cfg.pathB.Count > 0) ? cfg.pathB : cfg.pathA;
            var outp = new List<Vector3>();
            foreach (var p in src) outp.Add(ToV3(p));
            return outp;
        }

        Vector3 ToV3(Vector2 v) => new Vector3(v.x, 1f, v.y);

        public bool AllWavesCleared => !running && wavesDone >= cfg.waves.Count;

        /// <summary>已清波次（供 HUD 状态行显示进度）。</summary>
        public int WavesCleared => wavesDone;

        /// <summary>总波次（供 HUD 状态行显示进度）。</summary>
        public int TotalWaves => cfg != null && cfg.waves != null ? cfg.waves.Count : 0;
    }
}
