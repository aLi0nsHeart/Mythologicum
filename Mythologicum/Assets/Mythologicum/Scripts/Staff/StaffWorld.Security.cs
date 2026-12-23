using UnityEngine;
namespace Mythologicum
{
    public sealed partial class StaffWorld
    {
        private float garrisonRetryAt;
        private MercenaryWeaponSettings Weapon(MercenaryType type) => type==MercenaryType.Shotgunner?tuning.shotgunner:type==MercenaryType.Sniper?tuning.sniper:null;
        private float Range(StaffAgent worker)=>Mathf.Max(.1f,Weapon(worker.MercenaryType)?.range??tuning.shootingRange);
        private float Strength(StaffAgent worker)=>Mathf.Max(1,Weapon(worker.MercenaryType)?.strength??tuning.mercenaryStrength);
        private float Damage(StaffAgent worker)=>Mathf.Max(0,Weapon(worker.MercenaryType)?.damage??tuning.mercenaryDamage);
        private bool MobileMercenary(StaffAgent worker)=>worker!=null&&worker.Role==StaffRole.Mercenary&&worker.Actor!=null
            &&worker.Actor.Alive&&worker.Home.IsOpen&&worker.Home.Footprint.Definition.kind!=BuildingKind.Watchtower;
        private static MercenaryType HireType(ParkBuildingRecord home,MercenaryType type)=>home?.Footprint.Definition.kind==BuildingKind.Watchtower
            ?MercenaryType.Sniper:home?.Footprint.Definition.kind==BuildingKind.MercenaryHQ?type:MercenaryType.Rifleman;
        private bool HireTypeAvailable(ParkBuildingRecord home,MercenaryType type)=>type==MercenaryType.Rifleman
            ||type==MercenaryType.Sniper&&home.Footprint.Definition.kind==BuildingKind.Watchtower
            ||type==MercenaryType.Shotgunner&&home.Footprint.Definition.kind==BuildingKind.MercenaryHQ&&Progression?.ShotgunnersUnlocked==true;
        public float HireCost(ParkBuildingRecord home,MercenaryType type=MercenaryType.Rifleman)=>home==null?0:
            Mathf.Max(0,home.Footprint.Definition.hireCost*(Weapon(HireType(home,type))?.hireMultiplier??1));
        private float SalaryExtra(StaffAgent worker)=>worker.Home.Footprint.Definition.staffSalaryPerSecond
            *(Mathf.Max(0,Weapon(worker.MercenaryType)?.salaryMultiplier??1)-1);
        private void InitializeSpecialist(StaffAgent worker)
        {
            worker.Home.SpecialistSalaryPerSecond+=SalaryExtra(worker);
            worker.Actor.Health.Invulnerable = TutorialProtectionEnabled;
            worker.Actor.PredatorDeterrent=TutorialProtectionEnabled || worker.Role==StaffRole.Zookeeper&&Progression?.KeeperPredatorDeterrent==true;
            if(worker.Home.Footprint.Definition.kind==BuildingKind.Watchtower)
            {worker.Home.GarrisonInitialized=true;PositionSniper(worker);}
        }
        private void RefreshKeeperProtection()
        {
            foreach(var worker in workers) {
                if (worker.Actor == null) continue;
                worker.Actor.Health.Invulnerable = TutorialProtectionEnabled;
                bool enabled = TutorialProtectionEnabled || worker.Role == StaffRole.Zookeeper && Progression?.KeeperPredatorDeterrent == true;
                if (worker.Actor.PredatorDeterrent != enabled) creatures.SetPredatorDeterrent(worker.Actor,enabled);
            }
        }
        private void StaffWatchtowerGarrisons()
        {
            if(workQueryTime<garrisonRetryAt)return;
            garrisonRetryAt=workQueryTime+Mathf.Max(.1f,tuning.decisionInterval);
            foreach(var building in Buildings.Records)
                if(building.Footprint.Definition.kind==BuildingKind.Watchtower&&!building.GarrisonInitialized&&building.IsOpen)
                    TryHire(building,MercenaryType.Sniper);
        }
        private void PositionSniper(StaffAgent worker)
        {
            var footprint=worker.Home.Footprint;
            var position=footprint.Center(grid);
            position.y+=Mathf.Max(0,footprint.Definition.height-tuning.watchtowerPlatformInset)+worker.Actor.Definition.bodyScale.y;
            worker.Actor.transform.position=position;worker.Actor.Cell=footprint.AccessCell;
            worker.Actor.Route.Clear();worker.Actor.Motion.Velocity=Vector3.zero;worker.Actor.Goal=null;
            worker.Actor.AttractionPoseControlled=true;
            worker.Actor.AttractionHost=worker.Home;
        }
        private void TickWatchtower(StaffAgent worker)
        {
            PositionSniper(worker);
            if(!ValidCreature(worker.Target)||worker.Target.CarriedBy!=null||(!worker.Target.RetirementRequested
                &&(worker.Target.IsSedated||!IsExposed(worker.Target)))||!creatures.CanSee(worker.Actor,worker.Target,Range(worker))) worker.Target=null;
            if(worker.Target==null&&worker.DecisionTimer<=0)
            {
                worker.DecisionTimer=tuning.decisionInterval;
                foreach(var target in creatures.Agents)
                    if(ValidCreature(target)&&target.CarriedBy==null&&(target.RetirementRequested||!target.IsSedated&&IsExposed(target))
                        &&creatures.CanSee(worker.Actor,target,Range(worker))) {worker.Target=target;break;}
            }
            if(worker.Target==null){SetStatus(worker,StaffTask.Patrolling,"security.staff.watching");return;}
            SetStatus(worker,worker.Target.RetirementRequested?StaffTask.Retiring:StaffTask.Hunting,"security.staff.sniping");
            if(worker.ShotTimer<=0)
            {Shoot(worker,worker.Target,false);creatures.ApplyDamage(worker.Target,Damage(worker));if(!worker.Target.Alive)worker.Target.RetirementRequested=false;}
        }
    }
}
