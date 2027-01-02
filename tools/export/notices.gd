# 出力物に同梱する Godot と、Godot が含む第三者ライブラリのライセンス表記を書き出す（#532）。
# 使い方: godot --headless --script tools/export/notices.gd -- <出力ファイル>
extends SceneTree

func _init() -> void:
	var f := FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
	if f == null:
		quit(1)
		return
	f.store_string("Godot Engine\n\n" + Engine.get_license_text() + "\n\n")
	f.store_string("==== Godot が含む第三者の部品 ====\n\n")
	for c in Engine.get_copyright_info():
		f.store_string(c["name"] + "\n")
		for p in c["parts"]:
			for line in p["copyright"]:
				f.store_string("  Copyright " + line + "\n")
			f.store_string("  License: " + p["license"] + "\n")
		f.store_string("\n")
	var licenses := Engine.get_license_info()
	for key in licenses:
		f.store_string("==== " + key + " ====\n\n" + licenses[key] + "\n\n")
	f.close()
	quit(0)
