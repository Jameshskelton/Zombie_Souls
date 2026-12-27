using UnityEngine;

namespace LastBlock
{
    public enum WeaponKind { Fists, Plank, Knife, Spear }
    public enum Swing { Punch, Outward, Return, Slam, Cut, Reverse, Lunge, Poke, Brace }

    public sealed class Melee
    {
        public readonly WeaponKind kind;
        public readonly string label;
        public readonly float start, length;
        // Light sequence in order, followed by the heavy.
        public readonly MoveData[] moves;
        public Melee(WeaponKind kind,string label,float start,float length,params MoveData[] moves)
        {
            this.kind=kind; this.label=label; this.start=start; this.length=length; this.moves=moves;
        }

        static MoveData Move(string id,Swing swing,int wind,int active,int recovery,float damage,
            float cost,float radius,float step,bool stagger=false,float tracking=1)
            => new MoveData { id=id, swing=swing, startupTicks=wind, activeTicks=active,
                recoveryTicks=recovery,damage=damage,staminaCost=cost,fistRadius=radius,
                stepDistance=step,stagger=stagger,allowRollCancel=!stagger,tracking=tracking };

        public static Melee[] Set(MoveData[] fists) => new[]
        {
            new Melee(WeaponKind.Fists,"Fists",0,0,fists),
            new Melee(WeaponKind.Plank,"2×4",.13f,1.05f,
                Move("Swat",Swing.Outward,16,12,25,21,18,.074f,.14f,false,.65f),
                Move("Backhand",Swing.Return,14,12,26,23,19,.074f,.14f,false,.65f),
                Move("Slam",Swing.Slam,30,10,38,42,33,.074f,.24f,true,.45f)),
            new Melee(WeaponKind.Knife,"Knife",.065f,.34f,
                Move("Cut",Swing.Cut,5,5,9,10,7,.045f,.07f),
                Move("Reverse stab",Swing.Reverse,6,4,10,13,8,.045f,.10f),
                Move("Lunge",Swing.Lunge,12,6,21,26,19,.045f,.53f)),
            new Melee(WeaponKind.Spear,"Spear",1.02f,1.42f,
                Move("Poke",Swing.Poke,13,7,22,22,15,.052f,.13f,false,.28f),
                Move("Brace",Swing.Brace,23,17,31,37,27,.052f,0,true,.12f))
        };

        public static int Next(int index,int count) => count<=2 ? 0 : (index+1)%(count-1);
    }
}
