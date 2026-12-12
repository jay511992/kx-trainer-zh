#!/usr/bin/env python3
"""Merge v3 ui_translations.json + v4 locales into LangInject/ui_translations.json"""
from __future__ import annotations

import json
from pathlib import Path

from lang_paths import locales_dir

BASE = Path(__file__).resolve().parent
LOCALES = locales_dir()
OLD_JSON = BASE / "seed_ui_translations.json"
OUT = BASE / "ui_translations.json"

# v4 hotkey + hook-only strings (backend / MessageBox)
V4_EXTRA: dict[str, str] = {
    "Action": "操作",
    "Key": "按键",
    "Unbound": "未绑定",
    "Binding": "绑定中",
    # Hotkey action names (v4.1 backend)
    "Sprint": "冲刺",
    "Fly": "飞行",
    "Super Sprint": "超级冲刺",
    "Enable Sprint": "启用冲刺",
    "Auto Teleport": "自动传送",
    "Auto-Teleport": "自动传送",
    "Better Movement": "增强移动",
    "Climb Walls": "爬墙",
    "Invisibility": "隐身",
    "Air Walk": "空中行走",
    "Air Swim": "空中游泳",
    "Infinite Jump": "无限跳跃",
    "Inf Jump": "无限跳跃",
    "No Fog": "无雾",
    "NoClip (World)": "穿模（世界）",
    "NoClip (Objects)": "穿模（物体）",
    "Teleport to Cursor": "传送到光标",
    "Save TP Location": "保存传送点",
    "Unload TP Map": "卸载传送图",
    "Teleport Next": "下一传送点",
    "Teleport Previous": "上一传送点",
    "Save Position": "保存坐标",
    "Load Position": "加载坐标",
    # Hotkey descriptions (v4.1 — differs from v3 "Toggles..." / "Hold key..." wording)
    "Turn sprint on or off.": "切换冲刺开关。",
    "Hold for a burst of speed.": "按住获得短暂加速。",
    "Hold to fly up.": "按住向上飞行。",
    "Click to teleport to cursor.": "点击传送到光标位置。",
    "Turn wall climbing on or off.": "切换爬墙开关。",
    "Turn invisibility on or off.": "切换隐身开关。",
    "Move sideways and backward faster.": "侧移与后退更快。",
    "Turn air walking on or off.": "切换空中行走开关。",
    "Select the Air Swim movement state.": "选择「空中游泳」移动状态。",
    "Select the Infinite Jump movement state.": "选择「无限跳跃」移动状态。",
    "Turn fog off or on.": "切换雾效开关。",
    "Walk through world walls.": "穿世界墙体。",
    "Walk through objects.": "穿物体。",
    "Save your current position.": "保存当前坐标。",
    "Teleport to saved position.": "传送到已保存坐标。",
    "Teleport to the next point in the loaded map.": "传送到地图下一位置。",
    "Teleport to the previous point in the loaded map.": "传送到地图上一位置。",
    "Turn auto teleport on or off.": "切换自动传送开关。",
    "Save position to map maker.": "保存坐标到地图制作器。",
    "Unload the teleport map.": "卸载当前传送地图。",
    # Legacy v3 description strings (keep for older builds / Harmony fallback)
    "Toggles the sprint hack.": "切换冲刺功能。",
    "Hold key for a temporary burst of speed.": "按住键获得短暂加速。",
    "Hold key to apply upward force.": "按住键施加向上力。",
    "Hold key to teleport to the 3D cursor position.": "按住键传送到 3D 光标位置。",
    "Toggles the ability to climb walls.": "切换攀爬能力。",
    "Toggles player invisibility.": "切换玩家隐身。",
    "Toggles improved strafing/backward speed.": "切换改进的平移/后退速度。",
    "Toggles air walking.": "切换空中行走。",
    "Selects the 'Air Swim' movement state.": "选择「空中游泳」移动状态。",
    "Selects the 'Infinite Jump' movement state.": "选择「无限跳跃」移动状态。",
    "Toggles the in-game fog.": "切换游戏内雾效。",
    "Toggles collision with world geometry.": "切换与地形碰撞。",
    "Toggles collision with dynamic objects.": "切换与动态物体碰撞。",
    "Saves your current XYZ coordinates.": "保存当前 XYZ 坐标。",
    "Teleports to your saved coordinates.": "传送到已保存坐标。",
    "Teleports to the next location in the loaded map.": "传送到地图下一位置。",
    "Teleports to the previous location in the loaded map.": "传送到地图上一位置。",
    "Toggles the automatic teleportation sequence.": "切换自动传送序列。",
    "Saves current coordinates to the map maker.": "保存当前坐标到地图制作器。",
    "Clears the currently loaded teleport map.": "清除当前加载的传送地图。",
    "This hotkey is already bound to another action.": "此热键已绑定到其他功能。",
    "This hotkey is already bound to another action!": "此热键已绑定到其他功能！",
    "KX Trainer Pro": "KX 训练器 Pro_By:卡卡汉化",
    "KX Trainer Pro - v": "KX 训练器 Pro - v",
    "Login - KX Trainer Pro": "登录 - KX 训练器 Pro",
    "Select Process - KX Trainer Pro": "选择进程 - KX 训练器 Pro",
    "Guild Wars 2 is not running.": "Guild Wars 2 未运行。",
    "Waiting for Guild Wars 2...": "等待 Guild Wars 2...",
    "Overwrite default config?": "覆盖默认配置？",
    "A default config already exists. Do you want to overwrite it?": "默认配置已存在，是否覆盖？",
    "The Microsoft Edge WebView2 Runtime is not installed.": "未安装 Microsoft Edge WebView2 运行时。",
    "WebView2 environment pre-warm failed.": "WebView2 环境预热失败。",
    "WebView2 initialization did not create a CoreWebView2 instance.": "WebView2 初始化未创建 CoreWebView2 实例。",
    "Web UI assets missing": "Web UI 资源缺失",
    "WebView Error": "WebView 错误",
    "WebView2 Runtime Required": "需要 WebView2 运行时",
    "Loading UI...": "加载界面...",
    "Game is not ready yet. Wait until the status shows Ready.": "游戏尚未就绪，请等待状态显示为就绪。",
    "Press any key to bind to '": "按任意键绑定到 '",
    "ScanningMemory": "扫描内存",
    "ScanRetry": "扫描重试",
    "SelectingProcess": "选择进程中",
    "WaitingForProcess": "等待进程",
    "Routing": "导航",
    "System": "系统",
    "Debug": "调试",
    "Settings & About": "设置与关于",
    "Application": "应用",
    "Map Making": "地图制作",
    "Player State": "玩家状态",
    "Speed & Movement": "速度与移动",
    "World & Environment": "世界与环境",
    "Abilities & Physics": "技能与物理",
    "Enable Sprint": "启用冲刺",
    "Sprint Mode": "冲刺模式",
    "Sprint Speed": "冲刺速度",
    "Super Sprint Speed": "超级冲刺速度",
    "Fly Speed": "飞行速度",
    "Climb Angle": "爬墙角度",
    "Invis Value": "隐身值",
    "Air Walk Mode": "空中行走模式",
    "Better Movement": "增强移动",
    "No Fog": "无雾",
    "Climb Walls": "爬墙",
    "Invisibility": "隐身",
    "Air Walk": "空中行走",
    "Air Swim": "空中游泳",
    "Infinite Jump": "无限跳跃",
    "Inf Jump": "无限跳跃",
    "Fall": "坠落",
    "Legit": "保守",
    "Normal": "普通",
    "Off": "关",
    "On": "开",
    # v4.2 Quick Spot
    "Quick Spot": "快捷标点",
    "Save Quick Spot": "保存快捷标点",
    "Teleport Quick Spot": "传送至快捷标点",
    "Save your current position as the Quick Spot.": "将当前位置保存为快捷标点。",
    "Teleport to your saved Quick Spot.": "传送到已保存的快捷标点。",
    "No spot saved": "未保存快捷标点",
    # v4.2 storage / install location
    "Storage Setup Required": "需要配置存储",
    "Install location tip": "安装位置提示",
    "Install folder:": "安装文件夹：",
    "Data folder:": "数据文件夹：",
    "The trainer is installed inside your Documents data folder.": "训练器安装在「文档」数据文件夹内。",
    "The trainer is in your Documents data folder.": "训练器位于「文档」数据文件夹。",
    "The trainer is under OneDrive.": "训练器位于 OneDrive 下。",
    "Move it to a normal install folder for best results. Example: C:\\Games\\KX Trainer v2\\.": "建议移至常规安装目录以获得最佳效果。例如：C:\\Games\\KX Trainer v2\\。",
    "Move the trainer to a normal install folder such as C:\\Games\\KX Trainer v2\\. Your maps and settings stay in Documents.": "请将训练器移至常规安装目录，例如 C:\\Games\\KX Trainer v2\\。您的地图与设置仍保留在「文档」中。",
    "We found personal maps next to the trainer and moved them to Documents.": "我们在训练器旁发现了个人地图，已移至「文档」。",
    "Your maps moved": "地图已迁移",
    "Open folder": "打开文件夹",
    "Open parent folder": "打开上级文件夹",
    "Copy path": "复制路径",
    "Could not open the folder. Use Copy path and open it manually in File Explorer.": "无法打开文件夹。请复制路径后在资源管理器中手动打开。",
    "A file is blocking part of the storage path:": "有文件阻塞了部分存储路径：",
    "Could not create the folder:": "无法创建文件夹：",
    "A file is blocking the folder name:": "有文件阻塞了文件夹名称：",
    "The trainer could not create its data folders and must close.": "训练器无法创建数据文件夹，必须退出。",
    "The storage path is empty.": "存储路径为空。",
    # v4.2 status / misc
    "Build amazing maps. Try KX Map Studio!": "制作精彩地图，试试 KX Map Studio！",
    "© 2026 KX Tools. All rights reserved.": "© 2026 KX Tools. 保留所有权利。",
    "Many GW2 windows open. Choose one.": "检测到多个 GW2 窗口，请选择一个。",
    "Ready.": "就绪。",
    "Ready. Connected to GW2.": "就绪。已连接 GW2。",
    "GW2 found. Connecting...": "已发现 GW2，连接中...",
    "GW2 closed. Waiting to reconnect...": "GW2 已关闭，等待重新连接...",
    "GW2 running. Enter the game world.": "GW2 运行中，请进入游戏世界。",
    "Waiting for Gw2-64.exe...": "等待 Gw2-64.exe...",
    "Choose GW2": "选择 GW2",
    "No GW2": "未检测到 GW2",
    "Enter game": "进入游戏",
    "Your Personal folder:": "您的个人文件夹：",
    "Restart the trainer. Your settings and maps were not changed by this UI error.": "请重启训练器。您的设置与地图未因此界面错误而改变。",
    "Auto teleport settings": "自动传送设置",
    "Route settings": "路线设置",
    "Loop teleport order": "循环传送顺序",
    "Shuffle teleport order": "随机传送顺序",
    "Force teleport sync": "强制传送同步",
    "Vary timing": "随机间隔",
    "Filter packs...": "筛选传送包...",
    "Find packs for current map": "查找当前地图传送包",
    "No active pack": "无活动传送包",
    "Map source (kxtools/kx-maps)": "地图来源 (kxtools/kx-maps)",
    "Enter Coordinates": "输入坐标",
    "Use current position": "使用当前位置",
    "Update Position to Current": "更新为当前位置",
    "Teleport to the selected point": "传送到所选传送点",
    "UI error": "界面错误",
    "Overlay": "浮层",
    "Current": "当前",
    "Saved": "已保存",
    "Map": "地图",
    "Previous": "上一个",
}


def load_json(path: Path) -> dict[str, str]:
    if not path.is_file():
        return {}
    data = json.loads(path.read_text(encoding="utf-8"))
    return {str(k): str(v) for k, v in data.items() if k != v}


def main() -> None:
    merged: dict[str, str] = {}
    if OLD_JSON.is_file():
        merged.update(load_json(OLD_JSON))
    for name in ("ui-web.json", "ui-webui.json", "ui-main.json"):
        p = LOCALES / name
        if p.is_file():
            merged.update(load_json(p))
    merged.update(V4_EXTRA)

    # Drop identical entries and non-UI noise
    cleaned = {k: v for k, v in sorted(merged.items()) if k.strip() and k != v and not k.startswith("React.")}

    OUT.write_text(json.dumps(cleaned, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Wrote {len(cleaned)} entries -> {OUT.name}")


if __name__ == "__main__":
    main()
