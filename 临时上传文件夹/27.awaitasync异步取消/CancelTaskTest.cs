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

