REM https://www.datable.cn/docs/reference/cli

dotnet ./luban/Luban.dll ^
    -v ^
    -t lua ^
    -c lua-lua^
    --conf ./luban.conf ^
    -x outputCodeDir=../lua/config ^
    -x outputDataDir=../lua/config
pause