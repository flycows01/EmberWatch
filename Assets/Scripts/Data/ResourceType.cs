namespace EmberWatch
{
    // 五种资源，对应《系统设计补充GDD》§3.1
    public enum ResourceType
    {
        Wood,   // 木材 - 主建材
        Stone,  // 石材 - 夜间修复贵
        Fiber,  // 纤维 - 消耗品
        Food,   // 食物 - 回血
        Scrap   // 废铁 - 每关限量稀缺汇
    }
}
