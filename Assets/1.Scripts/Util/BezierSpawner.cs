using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BezierSpawner : MonoBehaviour
{
    //[SerializeField] Piece picePrefab;

    [SerializeField] Transform startTr;
    [SerializeField] Transform endTr;

    PoolingSystem<BezierSprite> pooingSystem;
    private void Start()
    {
        pooingSystem =  new PoolingSystem<BezierSprite>();
        
            
    }
    public Transform parent;
    public void Update()
    {
#if UNITY_EDITOR // (2026-12-05) S 키 테스트는 에디터에서만
        if (Input.GetKeyDown(KeyCode.S))
        {
            Debug.Log("Test Udpate S");
            for(int i =0;i< 10; i++)
            {
                BezierSprite piece = pooingSystem.GetObject<BezierSprite>();
                piece.transform.SetParent(parent);
                piece.gameObject.SetActive(true);

                Bezier.Instance.MoveTo(piece.transform, startTr.position, endTr.position, () =>
                {
                    piece.gameObject.SetActive(false);
                    Debug.Log("되는겨 ");
                });
            }
            
        }
#endif
    }

}
