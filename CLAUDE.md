# Unity Project Guide

## Unity Editor Control
Use the official `unity` CLI (`com.unity.pipeline`) via Bash instead of any legacy `com.unity.ai.assistant` MCP server.

- Check Editor connection: `unity status`
- Discover Editor commands: `unity command`
- Run live C# without full recompile: `unity command script eval --code "..."`
- Enter/stop Play Mode: `unity command editor.playmode start` / `stop`
- Run tests: `unity test`
- Open project with NVIDIA offload (when launching Editor directly): `nvidia-offload unity open . --accept-upgrades --until-ready`

If `unity status` reports Safe Mode or times out, fix C# compile errors first (Pipeline does not load in Safe Mode).
