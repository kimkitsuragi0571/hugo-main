+++
title = "C# 异步取消示例（CancellationTokenSource / CancellationToken / Task.Delay）"
date = "2026-11-18T09:00:00+08:00"
draft = false
slug = "dotnet-async-cancellation"
categories = [".NET开发"]
tags = ["笔记", "Dotnet", "异步", "async", "await", "CancellationToken"]
+++

`async/await` 的任务一旦开始跑，怎么让它**中途停下来**？答案是 `CancellationTokenSource` + `CancellationToken` 这套取消机制。

本文用一个最小例子演示：

- 一个「等 10 秒」的异步任务；
- 一个「3 秒后就取消」的后台计时器；
- 看这个 10 秒的等待是如何在 3 秒时被**中断**的。

---

## 一、完整脚本

```csharp
//首先还是定义cts管理员,获取token
using var cts = new CancellationTokenSource();
var token = cts.Token;

//一个3秒后自动取消的后台计时器
_ = Task.Run(async () =>
{
    await Task.Delay(3000);
    //3.让token变为取消状态(对比直接设置token变量之类的更好控制权限)
    cts.Cancel();
});

try
{
    //1.传入Token唯一的作用就是让这10s的等待状态可以被中断
    //2.Task.Delay内部不断检查token状态,如果token在10s之前被取消就报错
    await Task.Delay(10000, token);
    Console.WriteLine("任务正常完成");
}
catch (OperationCanceledException)
{
    Console.WriteLine("任务已被取消");
}
```

运行结果：等待 3 秒后打印「任务已被取消」，而不是等满 10 秒。

---

## 二、先分清三个对象

| 对象 | 作用 | 谁用 |
|------|------|------|
| `CancellationTokenSource`（cts） | 取消的**发起方**，相当于「管理员」 | 需要取消别人的人 |
| `CancellationToken`（token） | 取消的**通知**，只读，相当于「令牌」 | 被取消的任务 |
| `OperationCanceledException` | 取消发生后抛出的异常 | 捕获的人 |

<p style="color:#e11d48;font-weight:600">//让token变为取消状态(对比直接设置token变量之类的更好控制权限)</p>

关键点是**权限分离**：

- `token` 是**只读**的，拿到它的人只能「观察」是否被取消，**没有能力**去取消；
- 只有持有 `cts` 的代码才能调用 `Cancel()`。

如果用一个 `bool isCancelled` 标志到处传，任何拿到它的代码都能随手改成 `true`，控制权就散了；用 `CancellationTokenSource` 就相当于把「按按钮」的权限只留在管理员手里。

---

## 三、Token 是怎么中断等待的

把 `token` 传给 `Task.Delay(10000, token)`：

<p style="color:#e11d48;font-weight:600">//传入Token唯一的作用就是让这10s的等待状态可以被中断</p>

<p style="color:#e11d48;font-weight:600">//Task.Delay内部不断检查token状态,如果token在10s之前被取消就报错</p>

要点：

- **不是**「取消会把正在跑的代码强行杀掉」——C# 没有这种能力；
- 取消的本质是：**被取消方自己检查 token**，发现已取消就抛 `OperationCanceledException` 提前退出；
- `Task.Delay`、`Task.Wait`、`Stream.ReadAsync`、`HttpClient.SendAsync` 这些框架方法**内置了**这个检查，所以你只要把 token 传进去，它们就能被中断；
- 如果是你自己写的循环/耗时逻辑，就需要手动检查（见下文）。

---

## 四、异常：`OperationCanceledException`

```csharp
catch (OperationCanceledException)
{
    Console.WriteLine("任务已被取消");
}
```

- `cts.Cancel()` 触发后，等待中的 `Task.Delay` 会抛 `OperationCanceledException`；
- **只捕获这个具体异常**，不要用 `catch (Exception)` 一把抓——否则真正的程序错误也会被当成「取消」吞掉；
- `TaskCanceledException` 是它的子类，有些 API 会抛这个，`catch (OperationCanceledException)` 能一起接住。

---

## 五、工程里的常见写法

**1. 定时取消（不用自己开 Task）**

```csharp
using var cts = new CancellationTokenSource();
cts.CancelAfter(3000);              // 3 秒后自动 Cancel
await Task.Delay(10000, cts.Token); // 同样会被中断
```

**2. 主动检查，用于自己写的长循环**

```csharp
for (int i = 0; i < 1000; i++)
{
    token.ThrowIfCancellationRequested();   // 已取消就抛异常
    // 或者：if (token.IsCancellationRequested) break;
    DoWork(i);
}
```

- `ThrowIfCancellationRequested()`：抛异常退出，适合「整个任务作废」；
- `IsCancellationRequested`：自己判断，适合「要收尾/保存状态」的场景。

**3. `using` 释放**

`CancellationTokenSource` 实现了 `IDisposable`，`using var cts = ...` 能确保它被释放，避免内部定时器之类的资源泄漏。

---

## 六、小结

| 步骤 | 写法 | 说明 |
|------|------|------|
| 创建管理员 | `using var cts = new CancellationTokenSource();` | 只有它能发起取消 |
| 取令牌 | `var token = cts.Token;` | 只读，传给任务 |
| 触发取消 | `cts.Cancel();` 或 `cts.CancelAfter(ms);` | 设置 token 为取消状态 |
| 任务侧配合 | `await xxx(token)` / `token.ThrowIfCancellationRequested()` | 检查并抛 `OperationCanceledException` |
| 捕获 | `catch (OperationCanceledException)` | 只捕获取消异常 |

> 一句话记忆：**取消不是「杀线程」，而是「发信号 + 对方自觉检查」。** `CancellationTokenSource` 负责发信号，`CancellationToken` 负责传信号，任务自己负责看到信号后体面退出。
