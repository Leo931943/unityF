# 操場與足球遊戲

## 用 Unity 開啟

1. 從 GitHub 選擇 **Code → Download ZIP**，下載並解壓縮。
2. 在 Unity Hub 選擇 **Add / 從磁碟新增專案**，選取解壓後包含 `Assets`、`Packages`、`ProjectSettings` 的資料夾。
3. 使用 Unity **6000.3.19f1** 開啟；第一次匯入資源需要一些時間。
4. 開啟 `Assets/Scenes/PlaygroundScene.unity`，按 Play。

自由練習畫面按 Enter 開始足球單挑，按 P 開始操場賽跑。賽跑時交替按 A、D，Esc 返回自由練習。

## 建立 Windows 遊戲

下載的原始碼 ZIP 不是已編譯的遊戲。Unity 安裝 Windows Build Support 並啟用授權後，在 Unity 選擇 **Tools → Build Windows Game**。完成後執行 `Builds/UnityF/UnityF.exe`；分享時需將整個 `UnityF` 資料夾一起壓縮，不能只分享 exe。

天氣功能的個人 API 設定檔不包含在專案中，可參考 `Assets/StreamingAssets/weather-config.example.json`。
