# Cài đặt, cập nhật, gỡ bỏ

## Máy tính cần có gì?

Windows 10 phiên bản 1809 trở lên, hoặc Windows 11, bản 64 bit, và khoảng 200 MB trống. Ngoài ra không cần gì
khác: .NET có sẵn trong bộ cài, không cần quyền quản trị, cũng không cần mạng.

## Cài đặt

1. Mở `secsgemstudio-v<version>-setup.exe`.
2. Windows có thể hiện “Windows protected your PC”, vì tệp chưa được ký số. Hãy [kiểm tra tệp](#kiểm-tra-tệp)
   trước. Sau đó chọn “More info” rồi “Run anyway”.
3. Chọn ngôn ngữ. Studio cũng sẽ dùng ngôn ngữ đó, và bạn đổi lại trong Studio lúc nào cũng được.
4. Để nguyên mọi thứ, bấm “Tiếp tục” hai lần, rồi bấm “Cài đặt”.

Xong thì Studio nằm trong Start menu, ở mục “Barbatos Labs”. Bấm đúp vào một gói (`.sgspkg`) là mở được gói
đó.

## Dùng mà không cần cài

Ở máy không được phép cài phần mềm, hãy dùng `secsgemstudio-v<version>-portable.zip`. Giải nén toàn bộ vào một
thư mục rồi mở `SecsGemStudio.exe` trong đó. Vẫn là chương trình ấy, chỉ thiếu việc bấm đúp để mở gói: hãy mở
gói bằng **Mở gói**.

## Kiểm tra tệp

Người đưa tệp cho bạn cũng đưa kèm `SHA256SUMS.txt`. Lệnh dưới đây cho biết bản của bạn có mã gì:

```powershell
Get-FileHash .\secsgemstudio-*
```

Hai mã phải giống nhau, không phân biệt chữ hoa hay chữ thường. Nếu khác thì đừng mở tệp.

## Cập nhật

Mở bộ cài mới hơn và chọn cài lại, hoặc nâng cấp. Không cần gỡ bản cũ. Nếu Studio đang mở, bộ cài sẽ đóng nó,
và Studio hỏi bạn trước nếu còn gì chưa lưu.

## Gỡ bỏ

Trong phần cài đặt của Windows, ở danh sách ứng dụng đã cài, chọn SecsGemStudio rồi gỡ. Project của bạn vẫn
còn nguyên chỗ cũ. Những gì bạn đã thiết lập cũng còn, trong thư mục dưới đây. Không cần nữa thì xóa nó đi.

```
%LOCALAPPDATA%\Barbatos Labs\{6B0C7C5E-4E0B-4B59-9C53-1F5D0E7A2B94}
```

## Cài cho nhiều máy

```
secsgemstudio-v<version>-setup.exe /VERYSILENT /LANG=vietnamese
```

Lệnh này cài mà không hỏi gì, cho người đang chạy lệnh. `/LANG=english` là tiếng Anh. Thêm `/ALLUSERS` thì cài
cho mọi người trên máy đó, và khi ấy phải chạy bằng quyền quản trị.
