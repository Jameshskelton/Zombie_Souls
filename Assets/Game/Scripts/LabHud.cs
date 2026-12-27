using UnityEngine;

namespace LastBlock
{
    public sealed class LabHud : MonoBehaviour
    {
        public Survivor player;
        public Vitals vitals;
        public TrainingDummy dummy;
        public Zombie zombie;
        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        static void Meter(float y, string label, float value, float max, Color color)
        {
            GUI.Label(new Rect(34,y,100,24), label);
            Fill(new Rect(120,y+6,182,8),new Color(.2f,.22f,.23f));
            Fill(new Rect(120,y+6,182*value/max,8),color);
            GUI.Label(new Rect(312,y,42,24), Mathf.CeilToInt(value).ToString());
        }
        void OnGUI()
        {
            if (player == null || vitals == null) return;
            var old = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 540f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float w = Screen.width/scale, h = Screen.height/scale;
            Fill(new Rect(20,20,334,144),new Color(.03f,.04f,.06f,.86f));
            GUI.Label(new Rect(34,26,310,22),"COMBAT LAB    /    V0.8             " + player.Action);
            Meter(51,"HEALTH",vitals.Health,vitals.maxHealth,new Color(.97f,.33f,.22f));
            Meter(76,"STAMINA",vitals.Stamina,vitals.maxStamina,new Color(.45f,.83f,.62f));
            GUI.Label(new Rect(34,104,310,20),"PHASE " + player.CurrentPhase + "   TICK " + player.ActionTick
                + (player.Invulnerable ? "   I-FRAME" : "") + (player.SlowMotion ? "   SLOW-MO" : ""));
            GUI.Label(new Rect(34,124,310,20),"BUFFER " + BufferedActionNames.Name(player.BufferedInput)
                + "   " + (player.LockedTarget != null ? "LOCK " + player.LockedTarget.name : "FREE CAM"));
            if (player.CounterWindow>0)
                GUI.Label(new Rect(34,144,310,20),"PERFECT EVADE   •   LMB counter");
            else if (player.CounterAttack)
                GUI.Label(new Rect(34,144,310,20),"COUNTER");
            else if (player.LastRejection.Length > 0)
                GUI.Label(new Rect(34,144,310,20),"REJECTED " + player.LastRejection);
            if (dummy != null)
            {
                Fill(new Rect(20,168,334,54),new Color(.03f,.04f,.06f,.86f));
                GUI.Label(new Rect(34,166,310,20),"DUMMY HP " + Mathf.CeilToInt(dummy.Vitals.Health) + "/" + dummy.Vitals.maxHealth
                    + "   HITS " + dummy.HitCount + (dummy.Down ? "   DOWN" : ""));
                if (player.HitLog.Records.Count > 0)
                {
                    var last = player.HitLog.Records[player.HitLog.Records.Count - 1];
                    GUI.Label(new Rect(34,186,310,20),"LAST HIT " + last.Part + "  dmg " + last.Damage
                        + "  tick " + last.Tick + "  reach " + last.Reach.ToString("F2") + " m");
                }
            }
            if (zombie != null)
            {
                float y = dummy != null ? 224 : 164;
                Fill(new Rect(20,y,334,108),new Color(.03f,.04f,.06f,.86f));
                GUI.Label(new Rect(34,y+6,310,20),"ZOMBIE " + zombie.Action + "   PHASE " + zombie.CurrentPhase
                    + "   TICK " + zombie.ActionTick + (zombie.IsDead ? "   DOWN" : ""));
                GUI.Label(new Rect(34,y+26,310,20),"HP " + Mathf.CeilToInt(zombie.Vitals.Health) + "/" + zombie.Vitals.maxHealth
                    + "   ATTACKS " + zombie.TriggeredAttacks);
                var injury=zombie.Injury;
                if (injury.Broken && !zombie.IsDead)
                    GUI.Label(new Rect(34,y+46,310,20),"STANCE BROKEN   •   RMB critical");
                else if (zombie.CriticalReceived || zombie.CounterReceived)
                    GUI.Label(new Rect(34,y+46,310,20),zombie.CriticalReceived ? "CRITICAL" : "COUNTER HIT");
                else if (injury.Limping || injury.NeedsBite || injury.Disabled(BodyPart.LeftArm))
                    GUI.Label(new Rect(34,y+46,310,20),(injury.Crawling ? "CRAWLING   " : injury.Limping ? "LIMPING   " : "")
                        +(injury.NeedsBite ? "BITE ONLY" : injury.Disabled(BodyPart.LeftArm) ? "ARM DISABLED" : ""));
                else if (zombie.LastRejection.Length > 0)
                    GUI.Label(new Rect(34,y+46,310,20),"REJECTED " + zombie.LastRejection);
                if (zombie.Autonomous)
                {
                    GUI.Label(new Rect(34,y+66,318,20),"T   AUTO    " + zombie.Brain.Intent);
                    GUI.Label(new Rect(34,y+85,318,20),"Last " + zombie.Brain.Last + "    Wait " + zombie.Brain.Cooldown + " ticks");
                }
                else if (!zombie.IsDead && zombie.State == ZombieState.Free)
                {
                    if (injury.NeedsBite)
                    {
                        if (GUI.Button(new Rect(34,y+68,72,30),"Bite")) zombie.TriggerAttack(0);
                    }
                    else
                    {
                    if (GUI.Button(new Rect(34,y+68,72,30),"Sweep")) zombie.TriggerAttack(0);
                    if (GUI.Button(new Rect(112,y+68,72,30),"Swipe")) zombie.TriggerAttack(1);
                    if (GUI.Button(new Rect(190,y+68,72,30),"Overhead")) zombie.TriggerAttack(2);
                    if (GUI.Button(new Rect(268,y+68,62,30),"Jump")) zombie.TriggerAttack(3);
                    }
                }
            }
            var gear=player.Weapons;
            if (gear!=null)
            {
                Fill(new Rect(20,h-127,433,59),new Color(.03f,.04f,.06f,.87f));
                GUI.Label(new Rect(32,h-122,414,22),$"{gear.Current.label}     /     0  Fists      1  {gear.Slot(1)}      2  {gear.Slot(2)}");
                var nearby=gear.Nearby;
                string hint=gear.Progress>0 ? $"Picking up {nearby}   {gear.Progress}/{LabWeapons.PickupTicks}"
                    : nearby=="" ? "E  Pick up nearby weapon" : gear.Full ? "Slots full — drop a weapon" : "E  Pick up "+nearby;
                GUI.Label(new Rect(32,h-99,414,22),hint+"       G  Drop     Alt  Low strike");
            }
            var rig = player.cameraRig;
            if (rig && rig.Diagnostics)
            {
                Fill(new Rect(w-262,20,242,98),new Color(.03f,.04f,.06f,.86f));
                string lag = player.LastInputDelayMs < 0 ? "—" : player.LastInputDelayMs.ToString("F1") + " ms";
                GUI.Label(new Rect(w-250,26,230,22),"Move sample to motion    " + lag);
                GUI.Label(new Rect(w-250,48,230,22),$"Frame    {Time.unscaledDeltaTime*1000:F1} ms");
                GUI.Label(new Rect(w-250,70,230,22),$"Camera speed change    {rig.SpeedChange:F2} m/s");
                GUI.Label(new Rect(w-250,92,230,22),$"Boom    {rig.CurrentDistance:F2} m" + (rig.Obstructed ? "    Blocked" : ""));
            }
            if (player.LockedTarget && Camera.main)
            {
                var mark = Camera.main.WorldToViewportPoint(player.LockedTarget.position + Vector3.up*1.35f);
                if (mark.z > 0)
                {
                    float x = mark.x*w, y = (1-mark.y)*h;
                    Fill(new Rect(x-4,y-4,8,8),Color.black);
                    Fill(new Rect(x-3,y-3,6,6),new Color(1,.81f,.42f));
                }
            }
            Fill(new Rect(20,h-64,920,48),new Color(.03f,.04f,.06f,.8f));
            GUI.Label(new Rect(32,h-60,900,22),
                "WASD  Move      Shift  Sprint      Ctrl  Backstep      Space  Roll      F  Jump      LMB / RMB  Punch      Q  Lock      Wheel  Switch");
            GUI.Label(new Rect(32,h-40,900,22),
                "Middle click  Center      T  AI      Z/X/C/V  Script      R  Reset      F3  Diagnostics      F6  Model      Esc  Pause / settings");
            if (player.Paused)
            {
                Fill(new Rect(0,0,w,h),new Color(.01f,.02f,.03f,.65f));
                float x = w/2-140, y = h/2-148;
                GUI.Box(new Rect(x,y,280,296),"PAUSED");
                if (rig)
                {
                    GUI.Label(new Rect(x+20,y+34,240,24),$"Mouse sensitivity    {rig.sensitivity:F2}");
                    rig.sensitivity = GUI.HorizontalSlider(new Rect(x+20,y+60,240,20),rig.sensitivity,.02f,.4f);
                    rig.autoRecenter = GUI.Toggle(new Rect(x+20,y+85,240,24),rig.autoRecenter,"Auto-center while moving");
                    GUI.Label(new Rect(x+20,y+112,240,24),$"Impact camera    {rig.impactScale:P0}");
                    rig.impactScale=GUI.HorizontalSlider(new Rect(x+20,y+137,240,20),rig.impactScale,0,1);
                }
                player.vibration=GUI.Toggle(new Rect(x+20,y+163,240,24),player.vibration,"Controller vibration");
                if (GUI.Button(new Rect(x+20,y+200,240,34),"Resume")) player.SetPause(false);
                if (GUI.Button(new Rect(x+20,y+246,240,34),"Reset lab")) player.Restart();
            }
            GUI.matrix = old;
        }
    }
}
