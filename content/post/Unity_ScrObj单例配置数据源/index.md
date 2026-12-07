+++
title = "Unity 用 ScriptableObject 做配置数据源（单例管理 + 字典查找）"
date = "2026-12-06T21:30:00+08:00"
draft = false
slug = "unity-scriptableobject-config-singleton"
categories = ["Unity"]
tags = ["笔记", "Unity", "ScriptableObject", "单例", "配置"]
+++

`ScriptableObject` 是 Unity 里的「数据资产」：它不挂在场景里，可以像普通资源一样在 Project 面板创建、在 Inspector 里编辑、被多个对象共享。非常适合做**游戏配置表**。

这篇把配置串起来：

- `WeaponConfig`：一条武器配置（ScriptableObject）；
- `WeaponDataMgr`：继承已有的 `MonoSingletonBase<T>` 单例基类，启动时把配置收进字典，运行时按 ID 查；
- `WeaponDataMgrTest`：使用示例（装备武器、攻击）。

---

## 一、WeaponConfig.cs —— 一条配置

```csharp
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
```

`[CreateAssetMenu]` 让你能在 Project 面板右键 **Create → 游戏配置 → 武器** 创建配置资产。

<p style="color:#e11d48;font-weight:600">//WeaponConfig 是 ScriptableObject 资产，不能挂到场景物体上，只能 Create 出来放进 Assets</p>

---

## 二、WeaponDataMgr.cs —— 配置管理器

```csharp
using System.Collections.Generic;
using UnityEngine;

public class WeaponDataMgr : MonoSingletonBase<WeaponDataMgr>
{
    private Dictionary<string, WeaponConfig> _map = new Dictionary<string, WeaponConfig>();

    [Header("把所有武器配置拖这里")]
    public WeaponConfig[] allConfigs;

    protected override void Awake()
    {
        base.Awake();

        foreach (var config in allConfigs)
        {
            if (config != null && !_map.ContainsKey(config.weaponId))
            {
                _map.Add(config.weaponId, config);
            }
        }
    }

    public WeaponConfig Get(string id)
    {
        if (_map.TryGetValue(id, out var config))
        {
            return config;
        }
        return null;
    }
}
```

- 继承 `MonoSingletonBase<T>`，通过 `WeaponDataMgr.Instance` 访问；
- 启动时把 `allConfigs` 里的配置按 `weaponId` 建字典；
- `Get(id)` 是 O(1) 查找，查不到返回 `null`。

<p style="color:#e11d48;font-weight:600">//weaponId 必须唯一：重复的会被静默跳过（先放进去的赢），不会报错</p>

---

## 三、WeaponDataMgrTest.cs —— 使用示例

```csharp
using UnityEngine;

public class WeaponDataMgrTest : MonoBehaviour
{
    [Header("配置")]
    public string initialWeaponId = "weapon_001";

    private GameObject currentWeaponModel;
    private WeaponConfig currentConfig;

    void Start()
    {
        EquipWeapon(initialWeaponId);
    }

    public void EquipWeapon(string weaponId)
    {
        WeaponConfig newConfig = WeaponDataMgr.Instance.Get(weaponId);

        if (newConfig == null)
        {
            Debug.LogError($"未找到ID为 '{weaponId}' 的武器配置");
            return;
        }

        if (currentWeaponModel != null)
            Destroy(currentWeaponModel);

        currentConfig = newConfig;

        if (currentConfig.weaponPrefab != null)
        {
            currentWeaponModel = Instantiate(
                currentConfig.weaponPrefab,
                transform.position,
                Quaternion.identity,
                transform
            );
        }

        Debug.Log($"成功装备: {currentConfig.weaponName} | 伤害:{currentConfig.damage}");
    }

    public void Attack()
    {
        if (currentConfig == null) return;

        if (currentConfig.swingSound != null)
            AudioSource.PlayClipAtPoint(currentConfig.swingSound, transform.position);

        Debug.Log($"发动攻击！攻速:{currentConfig.attackSpeed} 伤害:{currentConfig.damage}");
    }
}
```

---

## 四、怎么用

1. Project 面板右键 → **Create → 游戏配置 → 武器**，建几个配置资产（改 `weaponId`、数值、拖预制体/音效/图标）；
2. 场景里建一个空物体，挂 **`WeaponDataMgr`**，把所有武器配置拖进 `allConfigs` 数组；
3. 再建一个空物体，挂 **`WeaponDataMgrTest`**，`initialWeaponId` 填初始武器；
4. 运行：启动时自动装备初始武器；调用 `EquipWeapon(id)` 可以动态换武器。

---

## 五、注意点

**1. `weaponId` 必须唯一**

`WeaponDataMgr.Awake` 里重复 ID 是**静默跳过**的（先放进去的赢），不会报错。建议在编辑器里加校验，或者给 `WeaponConfig` 加 `OnValidate` 检查。

**2. `WeaponConfig.cs` 里有重复的 `using`**

原代码里 `using UnityEngine;` 写了两遍（还有两个没用到的 `System.Collections`），编译能过但可以删掉，本文已清理。

**3. 配置资产要拖进 `allConfigs`**

`WeaponDataMgr` 不会自动扫描项目里的配置，必须手动把所有 `WeaponConfig` 资产拖进 `allConfigs` 数组；漏拖的配置在运行时查不到。

---

## 六、小结

| 文件 | 作用 |
|---|---|
| `WeaponConfig` | ScriptableObject，一条配置数据 |
| `WeaponDataMgr` | 继承单例基类，启动建字典，`Get(id)` 查配置 |
| `WeaponDataMgrTest` | 装备 / 攻击的使用示例 |

> 一句话记忆：**配置存成 ScriptableObject，启动时收进字典，运行时按 ID 查——改数值不用改代码。**
