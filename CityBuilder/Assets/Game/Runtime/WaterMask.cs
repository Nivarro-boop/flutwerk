using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Flutwerk
{
    public sealed partial class EnvironmentView
    {
        Mesh exclusion;
        MeshFilter barrier;
        FloodMap measured;
        int waterChange=-1;
        readonly List<Vector3> banks=new List<Vector3>();
        readonly List<int> bankIndex=new List<int>();

        // Schmale, zusammenhängende Streifen schreiben die HDRP-Wassermaske dort,
        // wo das Gelände tiefer als der Pegel liegt, aber kein Wasser hingelangt.
        void ExcludeDryLand(Town t)
        {
            if(measured!=t.Flood||waterChange!=t.Flood.Revision){
                measured=t.Flood;waterChange=t.Flood.Revision;
                banks.Clear();bankIndex.Clear();
                const int n=Landscape.Side;
                bool Protected(int k)=>!measured.Wet(k)&&t.Land.Grid[k]<t.Sea;
                for(int j=0;j<n;j++){
                    int row=j*n;
                    for(int i=0;i<n;i++){
                        if(!Protected(row+i))continue;
                        int first=i;while(i+1<n&&Protected(row+i+1))i++;
                        float a=first*4-1026,b=i*4-1022,z=j*4-1026;
                        int v=banks.Count;
                        banks.Add(new Vector3(a,0,z));banks.Add(new Vector3(a,0,z+4));
                        banks.Add(new Vector3(b,0,z+4));banks.Add(new Vector3(b,0,z));
                        bankIndex.Add(v);bankIndex.Add(v+1);bankIndex.Add(v+2);
                        bankIndex.Add(v);bankIndex.Add(v+2);bankIndex.Add(v+3);
                    }
                }
                if(banks.Count>0&&!exclusion){
                    var mask=new GameObject("Geschützte Ufer");mask.transform.SetParent(Root.transform);
                    var renderer=mask.AddComponent<MeshRenderer>();renderer.sharedMaterial=Resources.Load<Material>("FloodExclusion");
                    renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                    barrier=mask.AddComponent<MeshFilter>();
                    exclusion=new Mesh{name="Hochwasserschutz",indexFormat=IndexFormat.UInt32};
                    barrier.sharedMesh=exclusion;
                }
                if(exclusion){
                    exclusion.Clear();
                    exclusion.SetVertices(banks);exclusion.SetTriangles(bankIndex,0);
                    barrier.gameObject.SetActive(banks.Count>0);
                }
            }
            if(barrier)barrier.transform.position=Water.transform.position+Vector3.up*.12f;
        }
    }
}
