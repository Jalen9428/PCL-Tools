using System;
using System.Collections.Generic;

namespace PclTools
{
    // ======================================================================
    //  PCL「今日人品」算法（与 PCL 2.99 的 PageOtherTest.Jrrp() 逐行一致）
    //
    //      num  = round(|(hash1/3 + hash2/3) / 527| % 1001)
    //      hash1 = StableHash("asdfgbn" + 年内第几天 + "12#3$45" + 年 + "IUY")
    //      hash2 = StableHash("QWERTY" + 识别码 + "0*8&6" + 当月几号 + "kjhg")
    //      人品 = num < 970 ? round(num / 969 * 99) : 100
    //
    //  注意：hash2 用的是「当月几号」而不是年内天数，hash1 用的才是年内天数；
    //        Math.Round 为 .NET 默认的银行家舍入（ToEven），必须与 PCL 保持一致。
    // ======================================================================
    internal static class JrrpCalc
    {
        /// <summary>MeloongCore.StringExtensions.GetStableHashCode 的等价实现（djb2 变体，64 位）。</summary>
        public static ulong StableHash(string s)
        {
            ulong n = 5381UL;
            foreach (char c in s) n = (n << 5) ^ n ^ c;
            return n ^ 0xA98F501BC684032FUL;
        }

        /// <summary>PCL 内部的 0–1001 原始值（Jrrp() 里的 num）。</summary>
        public static int RawScore(int year, int dayOfYear, int dayOfMonth, string identify)
        {
            double a = (double)StableHash("asdfgbn" + dayOfYear + "12#3$45" + year + "IUY");
            double b = (double)StableHash("QWERTY" + identify + "0*8&6" + dayOfMonth + "kjhg");
            return (int)Math.Round(Math.Abs((a / 3.0 + b / 3.0) / 527.0) % 1001.0);
        }

        /// <summary>某一天、某识别码对应的人品值（0–100）。</summary>
        public static int Value(DateTime date, string identify)
        {
            int num = RawScore(date.Year, date.DayOfYear, date.Day, identify);
            return num < 970 ? (int)Math.Round((double)num / 969.0 * 99.0) : 100;
        }

        /// <summary>PCL 弹窗里跟在分数后面的那句吐槽（逐条取自 PageOtherTest.cs:1502-1549）。</summary>
        public static string Comment(int v)
        {
            if (v == 100) return "！100！100！！！！！（隐藏主题 欧皇彩 解锁）";
            if (v >= 98) return "！差点就到 100 了呢……";
            if (v >= 90) return "！好评如潮！";
            if (v >= 65) return "！今天运气不错呢！";
            if (v > 50) return "！还行啦，还行啦。";
            if (v == 50) return "！五五开……";
            if (v >= 40) return "！勉强还行吧……？";
            if (v >= 20) return "！呜……";
            if (v >= 11) return "？！不会吧……";
            if (v >= 1) return "……（是百分制哦）";
            return "？！（0 分时 PCL 会先让你同意一份“附加使用条款”）";
        }

        /// <summary>从 start（含当天）起向后找第一个命中 target 的日期；maxDays 内找不到返回 null。</summary>
        public static Nullable<DateTime> NextDate(int target, DateTime start, string identify, int maxDays, out int offsetDays)
        {
            DateTime d = start.Date;
            for (int i = 0; i < maxDays; i++)
            {
                if (Value(d, identify) == target) { offsetDays = i; return d; }
                d = d.AddDays(1);
            }
            offsetDays = -1;
            return null;
        }

        /// <summary>从 start 起向后收集前 count 个命中日期。</summary>
        public static List<DateTime> Collect(int target, DateTime start, string identify, int count, int maxDays)
        {
            var list = new List<DateTime>();
            DateTime d = start.Date;
            for (int i = 0; i < maxDays && list.Count < count; i++, d = d.AddDays(1))
                if (Value(d, identify) == target) list.Add(d);
            return list;
        }
    }
}
