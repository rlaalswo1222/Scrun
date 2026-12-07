using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 우주 맵 FBX(SpaceLoop_Z*.fbx)를 가져올 때 길 가운데 흰 갈매기 화살표(Z*_Paint)를 뺀다.
// 12/07 상준 "바닥에 줄 빼달라니까": 맵 배율이 5배가 되자 2개씩 26m마다 있는 흰 V자 화살표가 아바타 발밑을 계속 지나가며 줄처럼 보였다.
// 원본 FBX와 장면(SpaceLoop.unity)은 건드리지 않는다(장면은 FBX 프리팹을 그대로 쓰므로 다시 가져오면 화살표만 사라짐).
// 다시 살리려면 이 파일을 지우거나 Strip을 false로 두고 Version을 올린다. 맵 스크립트 쪽은 art/map/space_loop/scripts/sl_track.py PAINT.
public class SpaceLoopImportStrip : AssetPostprocessor
{
    const string Folder = "Assets/Scrun/SpaceLoop/Models/SpaceLoop_Z";
    const bool Strip = true;
    const uint Version = 1;

    public override uint GetVersion() => Version;

    void OnPostprocessModel(GameObject root)
    {
        if (!Strip || !assetPath.StartsWith(Folder)) return;
        var kill = new List<GameObject>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t != root.transform && t.name.EndsWith("_Paint")) kill.Add(t.gameObject);
        foreach (var g in kill) Object.DestroyImmediate(g);
    }
}
