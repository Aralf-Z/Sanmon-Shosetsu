using System;
using System.Collections.Generic;
using Game.Config.Battle;
using Sanmon.Core;
using Sanmon.GameEntity;
using Sanmon.Helper;
using Sanmon.Syztem;
using UnityEngine;

namespace Sanmon.Battle
{
    public class BattleSystem : SystemBase
    , ISystemUpdater
    {
        private const float PIPELINE_COST_TIME = 0.008f;//8ms

        private BattleNote _note;
        private DealDamagePipeline _dealDamagePipeline;
        private DealHealPipeline _dealHealPipeline;

        private bool _isDealing = false;

        private event Action<DamageInfo> e_onUnitDealDamage;
        private event Action<HealInfo> e_onUnitHeal;

        protected internal override void Init()
        {
            _note = this.Note().Get<BattleNote>();
            _dealDamagePipeline = new DealDamagePipeline();
            _dealHealPipeline = new DealHealPipeline();
        }

        public void RegisterEffect(List<Effect> newEffects)
        {
            EffectManager.Ins.RegisterEffect(newEffects);
        }
        
        public Unit RegisterUnit(Entity entity, Transform transform = null)
        {
            if(_note.allUnits.TryGetValue(entity, out var unit))
                return unit;
            
            var attri = entity.GetOrAddComponent<CmAttribute>();
            var res = entity.GetOrAddComponent<CmResource>();
            var bb = entity.GetOrAddComponent<CmBlackboard>();
            var buff = entity.GetOrAddComponent<CmBuff>();
            var tag = entity.GetOrAddComponent<CmTag>();
            var group = entity.GetOrAddComponent<CmGroup>();
            var eff = entity.GetOrAddComponent<CmEffect>();
            var trans =  entity.GetOrAddComponent<CmTransform>();
            var collider = entity.GetOrAddComponent<CmCollider>();

            entity.GetOrAddFunction<BattleFunction>();
            
            if(transform)
            {
                trans.SetBind(transform);
                collider.SetBind(transform);
            }
            
            var newUnit = new Unit(entity, attri, res, bb, buff, tag, group, eff, trans, collider);
            
            _note.allUnits.Add(entity, newUnit);
            
            eff.Add(EffectBuiltin.DAMAGE_PIPELINE);
            
            return newUnit;
        }
        
        public Unit RegisterUnit(string unitName, Transform transform)
        {
            var en = this.Entity().Require(unitName);
            var attri = en.AddComponent<CmAttribute>();
            var res = en.AddComponent<CmResource>();
            var bb = en.AddComponent<CmBlackboard>();
            var buff = en.AddComponent<CmBuff>();
            var tag = en.AddComponent<CmTag>();
            var group = en.AddComponent<CmGroup>();
            var eff = en.AddComponent<CmEffect>();
            var trans =  en.AddComponent<CmTransform>();
            var collider = en.AddComponent<CmCollider>();

            en.AddFunction<BattleFunction>();
            
            trans.SetBind(transform);
            
            var newUnit = new Unit(en, attri, res, bb, buff, tag, group, eff, trans, collider);
            
            _note.allUnits.Add(en, newUnit);
            
            eff.Add(EffectBuiltin.DAMAGE_PIPELINE);
            
            return newUnit;
        }
        
        public void UnregisterUnit(Unit unit, bool recycleEntity = true)
        {
            if (recycleEntity) this.Entity().Recycle(unit.entity);
            _note.allUnits.Remove(unit.entity);
        }
        
        public void OnUnitDealDamage(DamageInfo damageInfo)
        {
            _note.damageInfos.Enqueue(damageInfo);
            DealOnce();
        }

        public void OnUnitDealHeal(HealInfo healInfo)
        {
            _note.healInfos.Enqueue(healInfo);
            DealOnce();
        }

        public void OnUnitDealBuff(Unit caster, Unit carrier, int buffId)
        {
            SanmonLogger.LogInfo($"{caster.entity.GetComponent<CmInfo>()} add {buffId} buff on {carrier.entity.GetComponent<CmInfo>()}");
            
            var buff = new Buff(buffId)
            {
                caster = caster,
                carrier = carrier,
            };
            
            carrier.buff.Add(buff);
        }
        
        private void DealOnce()
        {
            if (_isDealing) return; //避免递归
            
            var timer = Time.realtimeSinceStartup;
            
            _isDealing = true;
            
            if (_note.damageInfos.Count > 0)
            {
                while (_note.damageInfos.Count > 0)
                {
                    var info = _note.damageInfos.Dequeue();
                    _dealDamagePipeline.Do(info);
                    e_onUnitDealDamage?.Invoke(info);
                }
            }

            if (_note.healInfos.Count > 0)
            {
                while (_note.healInfos.Count > 0)
                {
                    var info = _note.healInfos.Dequeue();
                    _dealHealPipeline.Do(info);
                    e_onUnitHeal?.Invoke(info);
                }
            }

            _isDealing = false;
            
            var time = ((Time.realtimeSinceStartup - timer) * 1000).ToString("F5");
            SanmonLogger.LogDebug($"伤害处理流程花费[{time}ms]", "测试");
        }
        
        /// <summary> 在指定阵营中查找自身以外的最近单位. 等距时保留先遇到的单位, 无匹配时返回 null. </summary>
        public Unit SearchNearestUnit(Unit self, Group group)
        {
            Unit nearest = null;
            Vector3? origin = null;
            var nearestDistanceSquared = float.PositiveInfinity;
            foreach (var unit in _note.allUnits.Values)
            {
                if (unit == self || unit.group.ServeFor != group)
                {
                    continue;
                }

                origin ??= self.transform.Position;
                var distanceSquared = (unit.transform.Position - origin.Value).sqrMagnitude;
                if (nearest == null || distanceSquared.CompareTo(nearestDistanceSquared) < 0)
                {
                    nearest = unit;
                    nearestDistanceSquared = distanceSquared;
                }
            }

            return nearest;
        }

        void ISystemUpdater.OnLogicUpdate(float dt)
        {
            
        }
    }
}
