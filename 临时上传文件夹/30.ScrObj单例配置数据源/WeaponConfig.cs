using System.Collections;
using System.Collections.Generic;
using UnityEngine;


using UnityEngine;

[CreateAssetMenu(fileName = "创建武器配置", menuName = "游戏配置/武器")]
public class WeaponConfig : ScriptableObject
{
    [Header("基础属性")]
    public string weaponName = "铁剑";
    public int damage = 10;
    public float attackSpeed = 1.0f;
    public string weaponId = "weapon_001"; 

    [Header("资源引用")]
    public GameObject weaponPrefab;   // 武器模型预制体
    public AudioClip swingSound;      // 挥砍音效
    public Sprite icon;               // UI图标
}