using System.Collections;
using UnityEngine;

public class BoatObstacle : MonoBehaviour
{
    [SerializeField] private GameObject boatPrefab;
    GameObject currentBoat;
    float timePass = 0f;
    float speed = 5f;
    [Header("Spawn Settings")]
    bool madeObjectLeft, madeObjectRight, reverse = false;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        StartCoroutine(onCoroutine());
    }

    // Update is called once per frame
    void Update()
    {
        timePass += Time.deltaTime;
        if (madeObjectRight)
        {
            currentBoat.transform.position -= (transform.forward/2 + transform.right) * speed * Time.deltaTime;
            /*if (transform.position.x < 120)
            {
                currentBoat.transform.rotation = Quaternion.Euler(0, 137, 0);
            }*/
            
        }
        else
        {
            currentBoat.transform.position += transform.right * speed * Time.deltaTime;
        }
    }
    IEnumerator onCoroutine()
    {
        int i = 0;
        while (true)
        {
            //Destroy(currentBoat);
            Debug.Log("Hey " + (int)timePass + " " + i);
            if (i % 3 == 0)
            {
                madeObjectRight = false;
                if (Random.Range(0, 1) == 0)
                {
                    currentBoat = Instantiate(boatPrefab, new Vector3(165, 22, 145), Quaternion.identity);
                    currentBoat.transform.rotation = Quaternion.Euler(0, 220
                        , 0);
                    madeObjectRight = true;
                }
                else
                {
                    currentBoat = Instantiate(boatPrefab, new Vector3(0, 3.0f, Random.Range(0, 58)), Quaternion.identity);
                    currentBoat.transform.rotation = Quaternion.Euler(0, 0, 90);
                }
            }
            i++;
            yield return new WaitForSeconds(15f);
        }
    }
}
