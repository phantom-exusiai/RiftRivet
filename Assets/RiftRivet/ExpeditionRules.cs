using System;
using UnityEngine;

namespace RiftRivet
{
    [Serializable]
    public class ExpeditionRules
    {
        public int resetHourUtc = 4;
        public float oreLossMin, oreLossMax, gearLossChance;
        public int skillCap, matchingWeight, xpStep;
        static ExpeditionRules data;
        public static ExpeditionRules Data => data ??= JsonUtility.FromJson<ExpeditionRules>(Resources.Load<TextAsset>("ExpeditionRules").text);
        public string LossRule => $"战败抽取：矿料损失 {oreLossMin:P0}–{oreLossMax:P0}，拾取装备每件有 {gearLossChance:P0} 遗失概率";
    }
}
