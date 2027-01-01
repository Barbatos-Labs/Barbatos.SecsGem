# Dây chuyền chạy hết lô này tới lô khác

Một kịch bản cho thấy HOST và máy nói gì với nhau về một lô. Nhà máy thì không bao giờ dừng ở một lô: cứ vài phút lại có
một lô vào, đi từ máy này sang máy khác, và khi lô thứ ba ở máy cuối cùng thì lô thứ chín đang chờ máy đầu tiên. Studio
chạy được cả như vậy, vẫn bằng những kịch bản và những bản tin đó.

## Xem một nhà máy trước

Trang đầu có ba nhà máy mẫu, ở mục **Xem một nhà máy chạy**. Chọn một cái rồi bấm **Chạy**, hướng dẫn sẽ dẫn bạn đi tiếp.

| Nhà máy | Có gì để xem |
| --- | --- |
| **Nhà máy: Đóng gói chip** | Chín công đoạn, mười một máy. Từng con chip có mã, dây hàn thỉnh thoảng bị đứt, và bạn thử rút cáp một máy |
| **Nhà máy: Một góc nhà máy wafer** | Các lô quay lại máy cũ cho lớp kế tiếp. Ai cũng chờ máy quang khắc, lô gấp đi trước, và một lô bị giữ vì số đo |
| **Nhà máy: Dây chuyền SMT** | Cuộn linh kiện nào đã nằm trên bo nào, và cả một ca sản xuất trong chừng một phút |

Cả ba đều là bản rút gọn. Lô thật có nhiều sản phẩm hơn, đi qua nhiều công đoạn hơn, và máy thật hiếm khi dùng chung số
event. Chúng là những project bình thường: sửa được, hoàn tác được, và lưu lại thành của bạn được.

## Cái gì đi qua dây chuyền?

| Từ | Nghĩa là gì |
| --- | --- |
| Sản phẩm | Thứ nhà máy làm ra, ví dụ cảm biến áp suất. Một project có thể có nhiều loại |
| Lô | Nhiều sản phẩm cùng loại đi cùng nhau qua nhà máy, mang chung một số lô |
| Từng sản phẩm trong lô | Một cái cụ thể, có mã riêng |
| Lộ trình | Các công đoạn mà lô lần lượt đi qua |
| Công đoạn | Một việc, ví dụ cắt hoặc hàn dây, cùng những máy làm được việc đó |
| Kế hoạch | Bao lâu thì có một lô vào, và có bao nhiêu lô |

## Khai báo sản phẩm

Mở trang **Sản xuất** rồi bấm **Thêm sản phẩm**. Lô nào cũng có số lô, sản phẩm nào cũng có mã, và cả hai được tạo ra từ
một mẫu:

| Trong mẫu | Sẽ thành |
| --- | --- |
| `{number:0000}` | Số đếm tăng dần, có bao nhiêu số không thì bấy nhiêu chữ số |
| `{date:yyMMdd}` | Ngày |
| `{product}` | Sản phẩm |
| `{lot.id}` | Số lô, dùng trong mã sản phẩm |

Dưới mỗi ô có sẵn một ví dụ. **Tỉ phần** ở đây là 3 và ở sản phẩm khác là 1 thì cứ bốn lô có ba lô là sản phẩm này.

## Khai báo lộ trình

Mỗi dòng ở mục **Lộ trình** là một công đoạn, lô đi qua các công đoạn từ trên xuống.

- **Máy**: mọi máy làm được công đoạn này. Lô vào máy đầu tiên đang rảnh.
- **Với mỗi lô**: kịch bản mà máy chạy với từng lô. Không có kịch bản thì lô chỉ nằm trên máy đúng số giây ở ô **Giây**,
  và không có bản tin nào.
- **Trước lô đầu tiên**: kịch bản chuẩn bị máy, chạy một lần. HOST kết nối và khai báo các report ở đây. Nếu sau này có lô
  bị giữ vì mất kết nối, máy chạy lại kịch bản này trước lô kế tiếp.
- **Recipe**, **Giây**, **± Giây** và **Hỏng, %**: máy phải làm gì, mất bao lâu, xê dịch bao nhiêu, và cứ một trăm sản
  phẩm thì hỏng mấy cái.

Kéo được một máy hoặc một kịch bản từ danh sách bên trái thả vào công đoạn, hoặc thả ra chỗ trống để có công đoạn mới. Bên
dưới là vật tư dùng ở công đoạn đang chọn: dây, khung hoặc keo. Mỗi loại có mẫu cho số lô vật tư, và cho biết một cuộn hay
một hộp đủ cho bao nhiêu sản phẩm. Hết thì lấy cái kế tiếp, như trên máy thật.

## Kịch bản của một công đoạn

Đó là một kịch bản bình thường, thêm hai điều.

Một là lô có sẵn tên. Viết một trong các tên sau vào bất kỳ ô nào, và mỗi lô có giá trị riêng ở đó:

| Trong một ô | Là gì |
| --- | --- |
| `{lot.id}`, `{lot.product}`, `{lot.size}` | Số lô, tên sản phẩm, lô có bao nhiêu cái |
| `{step.name}`, `{step.recipe}`, `{step.seconds}` | Công đoạn, recipe của nó, và lô này mất bao lâu |
| `{step.good}`, `{step.bad}`, `{step.material}` | Bao nhiêu cái còn tốt, bao nhiêu cái hỏng ở đây, và đã dùng vật tư nào |
| `{unit.code}`, `{unit.number}` | Một sản phẩm, dùng bên trong **Từng sản phẩm** |
| `{machine.name}` | Máy |

Hai là khi nhiều máy cùng làm được công đoạn, hãy chọn **Máy trên lộ trình** cho các bước ở **Chi tiết**. Khi đó một kịch
bản dùng chung cho mọi máy. Bước nào thêm vào một kịch bản như vậy thì đã được đặt sẵn như thế.

**Từng sản phẩm** đi qua phần thân một lần cho mỗi sản phẩm. Trong đó, **Quét mã** vẽ mã của sản phẩm rồi đọc lại, **Loại
sản phẩm** đánh dấu là hỏng, còn **Theo xác suất** rẽ sang ngả kia theo đúng số phần trăm bạn đặt.

Muốn thử riêng một kịch bản thì chọn **Kịch bản** cạnh nút **Chạy**. Nó chạy một lần, với một lô dùng thử.

## Cho chạy

1. Chọn **Dây chuyền** cạnh nút **Chạy**.
2. Chọn tốc độ. Một ca tám giờ mất chừng một phút ở 1000×.
3. Bấm **Chạy**. Từng máy được chuẩn bị, rồi các lô bắt đầu vào.

Kế hoạch quyết định lô nào vào, ở mục **Kế hoạch** của trang **Sản xuất**:

- **Hai lô cách nhau (giây)** và **Nhiều nhất trên dây chuyền**. Đủ số đó rồi thì lô kế tiếp chờ ở ngoài.
- **Tổng số lô**. Để trống thì dây chuyền chạy mãi, tới khi bạn kết thúc.
- **Lô gấp, %**. Các lô này được đi trước ở mọi chỗ phải chờ.
- **Số gieo ngẫu nhiên**. Cùng một số thì các lô ra y như nhau, mất thời gian như nhau và gặp đúng những trục trặc đó, dù
  máy nào nhận chúng. Hai lô tới một máy cùng lúc thì vẫn có thể đổi thứ tự cho nhau.

Chạy nhanh tới đâu thì cũng không câu trả lời nào bị muộn vì thế: đồng hồ chờ bên nào còn việc phải làm.

## Theo dõi

Bố cục **Theo dõi sản xuất** trong menu **Xem** dành cho việc này.

- Trên mặt bằng, mỗi lô là một hộp nhỏ. Nó chờ cạnh một máy, đi sang máy kế và nằm lên máy. Dưới tên máy ghi có bao nhiêu lô
  đang chờ và bao nhiêu lô đã xong. Khi các máy đứng sát nhau thì chỉ còn tên và thanh tiến độ: bấm vào một máy, hoặc đưa
  chuột tới, để đọc đủ.
- Panel **Lô hàng** có một dòng cho mỗi lô: đang ở đâu, bao lâu rồi, còn bao nhiêu cái tốt. Chọn một lô thì bên dưới hiện nó
  đã đi qua đâu, dùng vật tư nào, và từng sản phẩm với mã của nó. Cái nào hỏng thì ghi rõ hỏng ở đâu và vì sao.
- Bản vẽ hiện các bước của một lô, số lô nằm ở phía trên. Bấm vào số đó để theo dõi riêng lô này, bấm lần nữa để hiện lô mới
  nhất.
- Trace ghi lô của từng dòng. Nó không kể Select và Linktest, trừ khi bạn bật **Điều khiển HSMS**. Bấm chuột phải để chỉ xem
  các dòng của lô đó, nút **Xem trong trace** ở panel **Lô hàng** cũng làm vậy.

Chọn một lô ở một trong những chỗ này thì nó được chọn ở mọi chỗ.

## Khi một lô bị giữ

Kịch bản của công đoạn bị lỗi thì lô bị giữ lại ở đó, các lô khác vẫn đi tiếp. Panel **Lô hàng** cho biết vì sao. Sửa xong thì
bấm **Cho đi tiếp**, lô sẽ đi lại đúng công đoạn đó. **Cho đi tiếp tất cả** làm vậy với mọi lô đang giữ.

Máy nào không chuẩn bị được thì không nhận lô, và trên mặt bằng ghi **không chạy được**. Khi bạn cho một lô đi tiếp mà máy đó
làm được công đoạn của nó, máy được chuẩn bị lại ngay.

Máy nào mất kết nối thì quên các report, dù link tự nối lại ngay sau đó. Vì vậy nó được chuẩn bị lại trước khi nhận lô tiếp
theo. Chỉ lô đang nằm trên máy lúc đó bị giữ.

Máy còn nhớ các report chừng nào còn kết nối. Vì vậy kịch bản chuẩn bị chỉ chạy lại được nếu nó xóa các report cũ trước:
bước **Định nghĩa report** với danh sách trống làm việc đó.

## Nên biết

- Trace giữ một trăm nghìn dòng mới nhất, danh sách giữ 2000 lô đã xong gần nhất. Nhờ vậy Studio chạy được cả đêm.
- Mọi thứ ở đây đều hoàn tác được bằng Ctrl+Z, và AI agent cũng làm được.
- Dây chuyền còn chạy được [mà không cần cửa sổ](build-server.md), và ở đó tính là không đạt nếu có lô chưa đi hết.
- Khách hàng dùng số event khác thì bước dành cho máy trên lộ trình vẫn giữ số của bản chung. Studio có cảnh báo, và bạn sửa
  được ngay tại bước đó cho riêng khách này.
