# Trên build server

`SecsGemStudio.Bridge.exe` nằm cạnh Studio và chạy các kịch bản của một project mà không cần cửa sổ. Build
server gọi nó, rồi nhìn số trả về là biết mọi thứ có ổn không.

```powershell
.\SecsGemStudio.Bridge.exe run Fab12.sgs --all-customers --report out\junit.xml
```

`Fab12.sgs` là thư mục của một project. Để một gói (`.sgspkg`) ở đó cũng được. Trên build server chỉ cần bản
`.zip` của Studio, không phải cài gì.

## Các tùy chọn

| Tùy chọn | Tác dụng |
| --- | --- |
| `--scenario <id>` | Chạy kịch bản này. Ghi nhiều lần được. Không ghi nó và cũng không ghi `--line` thì chạy mọi kịch bản không do kịch bản khác gọi và không cần lô, rồi chạy dây chuyền |
| `--line` | Chạy dây chuyền: lô của mọi sản phẩm, mỗi lô đi qua các máy trên lộ trình của nó |
| `--lots <number>` | Dây chuyền làm bao nhiêu lô. Không ghi thì theo kế hoạch, hoặc 20 nếu kế hoạch không có điểm dừng |
| `--customer <id>` | Chạy theo khách hàng này. Ghi nhiều lần được |
| `--all-customers` | Chạy bản chung, rồi chạy theo từng khách hàng |
| `--speed <number>` | Một giây thật bằng bao nhiêu giây mô phỏng, từ 0.1 đến 1000. Không ghi thì là 10, riêng dây chuyền là 200 |
| `--timeout <seconds>` | Mỗi lần chạy được phép tối đa bao lâu, tính bằng giây thật. Không ghi thì là 300 |
| `--report <file>` | Ghi kết quả thành JUnit XML, định dạng mà phần lớn build server đọc được |

Dây chuyền được tính như một kịch bản nữa, tên là `Line`. Nó không đạt khi còn lô chưa đi hết, và báo cáo cho biết lô
nào và vì sao.

Id của kịch bản là tên tệp của nó, bỏ `.json`: `scenarios/lot-start.json` là `lot-start`. Khách hàng cũng vậy.

## Số trả về

| Số | Ý nghĩa |
| --- | --- |
| 0 | Không có kịch bản nào hỏng |
| 1 | Có kịch bản không đạt. Báo cáo có trace của nó, với mọi bản tin bằng SML |
| 2 | Chưa chạy gì: sai tên, project không đọc được, hoặc chỉ có kịch bản đi ra ngoài Studio |

Nó không bao giờ gửi gì tới máy thật. Kịch bản nào đi tới máy thật thì được bỏ qua, và báo không đạt nếu bạn
gọi đích danh.
