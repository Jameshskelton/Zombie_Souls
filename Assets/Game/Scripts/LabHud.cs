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
            GUI.Label(new Rect(34,26,310,22),"COMBAT LAB    /    04                   " + player.Action);
            Meter(51,"HEALTH",vitals.Health,vitals.maxHealth,new Color(.97f,.33f,.22f));
            Meter(76,"STAMINA",vitals.Stamina,vitals.maxStamina,new Color(.45f,.83f,.62f));
            GUI.Label(new Rect(34,104,310,20),"PHASE " + player.CurrentPhase + "   TICK " + player.ActionTick
                + (player.Invulnerable ? "   I-FRAME" : "") + (player.SlowMotion ? "   SLOW-MO" : ""));
            GUI.Label(new Rect(34,124,310,20),"BUFFER " + BufferedActionNames.Name(player.BufferedInput)
                + "   " + (player.LockedTarget != null ? "LOCK " + player.LockedTarget.name : "FREE CAM"));
            if (player.LastRejection.Length > 0)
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
                if (zombie.LastRejection.Length > 0)
                    GUI.Label(new Rect(34,y+46,310,20),"REJECTED " + zombie.LastRejection);
                if (zombie.Autonomous)
                {
                    GUI.Label(new Rect(34,y+66,318,20),"T   AUTO    " + zombie.Brain.Intent);
                    GUI.Label(new Rect(34,y+85,318,20),"Last " + zombie.Brain.Last + "    Wait " + zombie.Brain.Cooldown + " ticks");
                }
                else if (!zombie.IsDead && zombie.State == ZombieState.Free)
                {
                    if (GUI.Button(new Rect(34,y+68,72,30),"Sweep")) zombie.TriggerAttack(0);
                    if (GUI.Button(new Rect(112,y+68,72,30),"Swipe")) zombie.TriggerAttack(1);
                    if (GUI.Button(new Rect(190,y+68,72,30),"Overhead")) zombie.TriggerAttack(2);
                    if (GUI.Button(new Rect(268,y+68,62,30),"Jump")) zombie.TriggerAttack(3);
                }
            }
            Fill(new Rect(20,h-45,920,28),new Color(.03f,.04f,.06f,.8f));
            GUI.Label(new Rect(32,h-41,900,24),
                "WASD  Move      Shift  Sprint      Space  Roll      F  Jump      LMB  Light      RMB  Heavy      Q  Lock-on      T  AI     Z/X/C/V  Script      R  Reset      Esc  Pause");
            if (player.Paused)
            {
                Fill(new Rect(0,0,w,h),new Color(.01f,.02f,.03f,.65f));
                GUI.Box(new Rect(w/2-110,h/2-62,220,124),"PAUSED");
                if (GUI.Button(new Rect(w/2-90,h/2-30,180,32),"Resume")) player.SetPause(false);
                if (GUI.Button(new Rect(w/2-90,h/2+10,180,32),"Reset lab")) player.Restart();
            }
            GUI.matrix = old;
        }
    }
}
