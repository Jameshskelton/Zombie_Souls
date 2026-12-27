using UnityEngine;

namespace LastBlock
{
    // One physical model per available item. Reparenting keeps drops and
    // inventory mutually exclusive. Slot zero is always unarmed.
    public sealed class LabWeapons
    {
        public const int PickupTicks=12;
        readonly Survivor owner;
        readonly Melee[] catalog;
        readonly Transform[] models;
        readonly int[] slots=new int[3];
        readonly Material wood,steel,wrap;
        int selected,pending;
        public int Progress {get;private set;}
        public Melee Current => catalog[slots[selected]];
        public string Slot(int i) => slots[i]==0 ? "—" : catalog[slots[i]].label;
        public string Nearby { get { int i=Nearest(); return i==0 ? "" : catalog[i].label; } }
        public bool Full => slots[1]!=0 && slots[2]!=0;
        public Transform Held => models[slots[selected]];
        public LabWeapons(Survivor player)
        {
            owner=player;
            catalog=Melee.Set(player.moves);
            models=new Transform[catalog.Length];
            var source=player.pose.hips.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            Material Tint(Color c)
            {
                var m=new Material(source);
                m.SetColor("_BaseColor",c);
                return m;
            }
            wood=Tint(new Color(.73f,.43f,.19f));
            steel=Tint(new Color(.79f,.86f,.91f));
            wrap=Tint(new Color(.19f,.16f,.13f));
            for (int i=1;i<catalog.Length;i++)
            {
                var item=catalog[i];
                var root=models[i]=new GameObject(item.label).transform;
                float end=item.length;
                if (item.kind==WeaponKind.Plank)
                {
                    Part(root,wood,-.11f,end,.056f,.116f);
                    Part(root,wrap,-.08f,.09f,.062f,.12f);
                }
                else
                {
                    bool knife=item.kind==WeaponKind.Knife;
                    Part(root,knife?wrap:wood,knife?-.09f:-.44f,item.start,.036f,.04f);
                    Part(root,wrap,-.06f,.06f,.045f,.05f);
                    Part(root,steel,item.start-.015f,item.start,.07f,.115f);
                    Part(root,steel,item.start,end-.065f,.018f,.069f);
                    Part(root,steel,end-.065f,end,.012f,.034f);
                }
            }
        }

        static void Part(Transform parent,Material mat,float from,float to,float width,float height)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.layer=2;
            var c=obj.GetComponent<Collider>();
            c.enabled=false;
            Object.Destroy(c);
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=Vector3.forward*((from+to)*.5f);
            obj.transform.localScale=new Vector3(width,height,to-from);
            obj.GetComponent<MeshRenderer>().sharedMaterial=mat;
        }

        public void Dispose()
        {
            foreach (var t in models) if (t) Object.Destroy(t.gameObject);
            Object.Destroy(wood); Object.Destroy(steel); Object.Destroy(wrap);
        }

        public void Reset(Vector3 spawn,Quaternion facing)
        {
            Cancel();
            selected=slots[1]=slots[2]=0;
            for (int i=1;i<models.Length;i++)
                Ground(i,spawn+facing*new Vector3((i-2)*1.55f,0,.9f),facing);
        }

        static bool Floor(Vector3 p,out RaycastHit hit)
            => Physics.Raycast(p+Vector3.up*.45f,Vector3.down,out hit,1.1f,1,QueryTriggerInteraction.Ignore);

        void Ground(int id,Vector3 point,Quaternion facing)
        {
            var t=models[id];
            t.SetParent(null,false);
            if (Floor(point,out var floor)) point=floor.point;
            t.SetPositionAndRotation(point+Vector3.up*.065f,facing);
            t.gameObject.SetActive(true);
        }

        int Nearest()
        {
            int best=0;
            float range=1.45f;
            var origin=owner.transform.position+Vector3.up*.7f;
            for (int i=1;i<models.Length;i++)
            {
                if (slots[1]==i || slots[2]==i) continue;
                var point=models[i].position;
                float dist=Vector3.Distance(origin,point);
                if (dist>=range || CombatResolver.Occluded(origin,point,1)) continue;
                best=i; range=dist;
            }
            return best;
        }

        public void Cancel() { pending=Progress=0; }
        void Select(int slot)
        {
            Cancel();
            if (slot!=0 && slots[slot]==0) return;
            if (Held) Held.gameObject.SetActive(false);
            selected=slot;
            if (Held)
            {
                Held.SetParent(owner.pose.hands[1],false);
                Held.localPosition=Vector3.zero;
                Held.localRotation=Quaternion.identity;
                Held.gameObject.SetActive(true);
            }
        }

        public bool Read(LabInput input)
        {
            int before=selected;
            if (input.Unarmed.WasPressedThisFrame()) Select(0);
            else if (input.First.WasPressedThisFrame()) Select(1);
            else if (input.Second.WasPressedThisFrame()) Select(2);
            else if (input.Drop.WasPressedThisFrame() && selected!=0)
            {
                var root=owner.transform;
                var point=root.position+root.forward*.65f;
                if (Floor(point,out var hit) && !CombatResolver.Occluded(root.position+Vector3.up*.7f,hit.point+Vector3.up*.065f,1))
                {
                    int id=slots[selected];
                    slots[selected]=selected=0;
                    Ground(id,point,root.rotation);
                    Cancel();
                }
            }
            else if (input.Pickup.WasPressedThisFrame() && !Full)
            {
                Cancel();
                pending=Nearest();
            }
            return before!=selected;
        }

        public bool Tick(bool allowed)
        {
            if (pending==0) return false;
            if (!allowed || pending!=Nearest()) { Cancel(); return false; }
            if (++Progress<PickupTicks) return false;
            int slot=slots[1]==0 ? 1 : 2;
            slots[slot]=pending;
            Select(slot);
            return true;
        }
    }
}
