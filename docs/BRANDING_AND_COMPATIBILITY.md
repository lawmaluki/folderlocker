# Folden branding and Folderlock compatibility

Folden 0.2.0-preview.5 uses the new name in the application, installer, Start menu,
Explorer command, new padlock shortcuts and current walkthrough. The new host is
`Folden.exe`, and its assembly/product metadata also identifies Folden.

The old name remains in compatibility details:

- `.folderlock` vault directories, authenticated format/context strings and
  existing-folder bindings are unchanged. Renaming these identifiers would make
  existing data incompatible; branding does not migrate encryption formats.
- The local state directory remains `%LOCALAPPDATA%\Folderlock`, including
  working/recovery files, locks, diagnostics and optional Hello enrollment records.
- The installer AppId, ownership marker, Explorer registry-key identity and
  application mutex/IPC names remain stable. Recognized older installations
  update in place; fresh installs use `Programs\Folden`.
- A `Folderlock.exe` compatibility apphost loads the same `Folden.dll` as the
  canonical host. It is copied from that host at build and publish time and
  contains no credentials. Both names participate in running-app checks.
- Previously created padlock shortcuts are retained. New shortcuts say Folden.
  Legacy app-owned Start menu/desktop entries are removed only when their target
  matches the installation being updated; unrelated entries are preserved.
- Source directories, namespaces, launcher script filenames, historical releases
  and the GitHub repository URL retain their established names.

The installer does not open, move, rename, upgrade or delete a vault. Its lifecycle
checks verify branded registration, the compatibility host, an owned legacy menu
update and preservation of synthetic vault/recovery files. A real installed copy
is retained when the isolated test AppId is used.
