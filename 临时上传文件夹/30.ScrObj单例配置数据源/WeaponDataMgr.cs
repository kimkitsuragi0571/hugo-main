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