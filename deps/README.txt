把需要一起打包的文件放在这个目录：

- bundle.bin
- LibNET30.dll、msvcr80.dll、msvcp80.dll
- wd64.dll、wd32.dll、wd64.sys、wd32.sys、wd_license.txt

build.ps1 会自动检测并作为嵌入资源编译进主程序。没有这些文件不影响编译，只是对应功能不可用。
