using KSerialization;

namespace Baiye.PressureFlow
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PressureValveControl:KMonoBehaviour,ISidescreenButtonControl
    {
        [Serialize] bool isOpen=true;
        public bool IsOpen=>isOpen;
        ValveBase valve;Operational operational;KBatchedAnimController anim;
        HashedString currentClip;
        static readonly Operational.Flag Manual=new Operational.Flag("BaiyeValveManualOpen",Operational.Flag.Type.Requirement);
        protected override void OnSpawn()
        {
            base.OnSpawn();valve=GetComponent<ValveBase>();operational=GetComponent<Operational>();anim=GetComponent<KBatchedAnimController>();
            PressureDevices.RegisterValveControl(valve,this);Subscribe((int)GameHashes.OperationalChanged,Changed);SetOpen(isOpen);
        }
        public void SetOpen(bool value){isOpen=value;operational?.SetFlag(Manual,isOpen);RefreshAnimation();}
        void Changed(object data)=>RefreshAnimation();
        internal void RefreshAnimation()
        {
            if(ReferenceEquals(anim,null)||ReferenceEquals(valve,null))return;
            bool open=isOpen&&(ReferenceEquals(operational,null)||operational.IsOperational)&&valve.CurrentFlow>0;
            HashedString next=open?"open":"closed";
            if(next!=currentClip){currentClip=next;anim.Play(next);}
        }
        public string SidescreenButtonText=>PressureText.T(isOpen?"关闭阀门":"开启阀门",isOpen?"Close valve":"Open valve");
        public string SidescreenButtonTooltip=>PressureText.T("手动开关，保留流量设定；开启后仍受自动化与供电条件控制。","Manual switch preserves the flow setpoint. Automation and power requirements still apply when open.");
        public string SidescreenTitle=>PressureText.T("阀门开关","Valve switch");
        public bool SidescreenEnabled()=>true;
        public bool SidescreenButtonInteractable()=>true;
        public void OnSidescreenButtonPressed()=>SetOpen(!isOpen);
        public void SetButtonTextOverride(ButtonMenuTextOverride textOverride){}
        public int HorizontalGroupID()=>-1;
        public int ButtonSideScreenSortOrder()=>0;
        protected override void OnCleanUp(){Unsubscribe((int)GameHashes.OperationalChanged,Changed);PressureDevices.UnregisterDevice(valve);base.OnCleanUp();}
    }
}
