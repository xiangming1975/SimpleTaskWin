# Project instructions

## SimpleTaskWin 项目规则

- 每次推送到 GitHub（提交或标签）前，先更新 README.md：功能变更写入「操作」或「亮点」对应小节，版本变更追加到「版本」小节。
- 发布 Release 用 `git tag vX.Y.Z && git push origin vX.Y.Z`，由 Actions 自动编译并上传 exe；发布前同步 csproj 里的 `<Version>`。
