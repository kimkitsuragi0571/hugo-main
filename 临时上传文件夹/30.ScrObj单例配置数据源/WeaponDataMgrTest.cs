using UnityEngine;

public class WeaponDataMgrTest : MonoBehaviour
{
    [Header("配置")]
    // 初始武器ID，在面板填写即可
    public string initialWeaponId = "weapon_001";

    [Header("运行时引用")]
    private GameObject currentWeaponModel;
    private WeaponConfig currentConfig;

    void Start()
    {
        // 1. 基础用法：游戏启动时获取初始武器配置并生成模型
        EquipWeapon(initialWeaponId);
    }

    /// <summary>
    /// 2. 进阶用法：动态切换武器（捡装备/商店购买都调这个方法）
    /// </summary>
    public void EquipWeapon(string weaponId)
    {
        // 通过单例管理器获取配置
        WeaponConfig newConfig = WeaponDataMgr.Instance.Get(weaponId);

        if (newConfig == null)
        {
            Debug.LogError($"未找到ID为 '{weaponId}' 的武器配置");
            return;
        }

        // 销毁旧武器模型
        if (currentWeaponModel != null)
        {
            Destroy(currentWeaponModel);
        }

        // 更新当前配置缓存
        currentConfig = newConfig;

        // 生成新武器模型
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

    /// <summary>
    /// 示例：使用当前武器的攻击速度和音效
    /// </summary>
    public void Attack()
    {
        if (currentConfig == null) return;

        // 播放挥砍音效
        if (currentConfig.swingSound != null)
        {
            AudioSource.PlayClipAtPoint(currentConfig.swingSound, transform.position);
        }

        Debug.Log($"发动攻击！攻速:{currentConfig.attackSpeed} 伤害:{currentConfig.damage}");
    }
}