# 拾光双拼 · PhotoPair 1S

Windows 离线批量拼图工具。将两张照片排在一张 148 × 100 mm 相纸上，按中线裁开即可得到两张 74 × 100 mm 的照片。

- 自动校正 EXIF 方向，横拍自动旋转，支持手动裁切和缩放
- 镜像白边、相纸配色、裁切标记、拍摄日期和多行文字
- 八款内置字体，支持本地 TTF / OTF 导入
- 批量导出 300 DPI JPG 或 PNG，可保存排版模板

## 构建与自检

在 64 位 Windows 10 / 11 上使用 .NET Framework 4.8 和 PowerShell 构建。保留 fonts 文件夹内的原始字体和许可文件。

~~~powershell
.\build.ps1
Start-Process .\PhotoPair-1S.exe -ArgumentList '--test' -Wait -PassThru | Select-Object ExitCode
~~~

退出码 0 表示自检通过。自检不会发送打印任务。双击生成的 PhotoPair-1S.exe 运行。

## 打印

建议先导出原图，传到手机后通过米家打印。Windows 直打为实验功能，使用 Microsoft IPP Class Driver 时曾出现出纸不完整的情况，原因尚未确定。

[使用说明](使用说明.md) · [字体效果](八款字体对照.png)

内置字体使用 SIL Open Font License 1.1，各字体版权和许可见 [fonts](fonts) 目录。
