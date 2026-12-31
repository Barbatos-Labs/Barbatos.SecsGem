# Tự vẽ một kịch bản

Trang này đi từ một project trống tới một lô do HOST ra lệnh chạy và máy chạy xong. Mất khoảng năm phút, và
mọi chữ ở đây đều đúng như chữ trên cửa sổ.

## Một project có một máy

1. Chọn **Tạo project mới** ở trang đầu. Có sẵn một HOST tên là MES, và một kịch bản chỉ có một bước, **Bắt
   đầu**.
2. Ở trang **Project** bên trái, bấm dấu cộng cạnh **Máy và HOST**. Máy mới hiện ngay trên mặt bằng, có sẵn
   link tới MES. Máy đã biết hai lệnh START và STOP, cùng hai event 101 ProcessStart và 102 ProcessEnd.

## Việc của HOST

Chọn bước **Bắt đầu** trong bản vẽ. Sau đó, ở trang **Các bước** bên trái, bấm đúp lần lượt vào các bước dưới
đây. Mỗi bước sẽ đứng sau bước đang chọn và được nối sẵn dây:

1. **Kết nối**
2. **Thiết lập giao tiếp**
3. **Bật/tắt event**. Không chọn event nào nghĩa là bật tất cả.
4. **Gửi lệnh từ xa**. Trong **Chi tiết** ở cột phải, chọn START ở ô **Lệnh (RCMD)**.
5. **Chờ event**. Chọn 102 ProcessEnd ở ô **Event (CEID)**.
6. **Đạt**

## Việc của máy

Bấm vào chỗ trống trong bản vẽ để không còn bước nào đang chọn. Rồi bấm đúp:

1. **Khi nhận lệnh từ xa**, với START ở ô **Lệnh (RCMD)**. Mỗi lần START tới, một nhánh riêng bắt đầu từ đây.
2. **Chờ một lúc**, với **Số giây** là 3. Đây là lúc máy đang làm việc.
3. **Phát event**, với 102 ProcessEnd ở ô **Event (CEID)**

Bây giờ bấm **Chạy**. HOST gửi START, máy trả lời, làm việc trong ba giây rồi báo đã xong, và kịch bản
**Đạt**.

## Studio nói gì về kịch bản này?

Trang **Vấn đề** có một dòng, [SGS2003](errors.md#sgs2003): khi hết giờ sẽ không có gì xảy ra. HOST chờ
ProcessEnd, nhưng chưa ai nói phải làm gì nếu nó không bao giờ tới. Vậy thì ta nói:

1. Kéo dây từ cổng **Hết giờ** của bước **Chờ event** ra chỗ trống rồi thả. Studio hỏi bước tiếp theo là gì.
2. Chọn **Không đạt** rồi ghi **Lý do**, ví dụ “ProcessEnd không tới”.

Muốn thấy chuyện đó xảy ra, hãy chọn **Phát event**, đánh dấu **Bỏ qua bước này** rồi chạy lại. Sau 60 giây mô
phỏng, kịch bản không đạt, và lý do của bạn nằm ở dòng cuối. Chọn tốc độ 20× thì chỉ mất ba giây.

## Cổng và dây

Dây đi từ cổng bên phải của một bước tới cổng bên trái của bước sau. Màu cho biết cái gì đi qua dây:

| Màu | Cái gì đi qua |
| --- | --- |
| trắng | Đường đi: bước nào tiếp theo |
| tím | Một máy |
| cam | Một bản tin |
| xanh lá | Một giá trị |

Chỗ nào nối không hợp lý thì dây không dính, và Studio nói lý do trước khi bạn thả chuột. Bước nào đã chọn máy
trong **Chi tiết** thì không cần dây tím. Bấm vào một dây để chọn, rồi bấm Delete để bỏ nó đi. Khi có nhiều bước cùng
nói về một máy, dùng một bước **Máy** nối tới tất cả sẽ đỡ việc hơn: muốn đổi máy thì chỉ sửa một chỗ.

## Kéo thả

Thứ gì có trong danh sách thì kéo vào bản vẽ được. Dòng chữ cạnh con trỏ cho biết thả ra sẽ thành gì, còn chỗ sẽ
nhận có viền xanh. Nếu có nhiều cách dùng, Studio hỏi khi bạn thả.

| Kéo | Thành |
| --- | --- |
| Một bước ở trang **Các bước** | Chính bước đó |
| Một bản tin ở trang **Bản tin** | Bước dành riêng cho nó, ví dụ **Gửi lệnh từ xa** cho S2F41, hoặc **Gửi bản tin**, **Chờ bản tin trên link**, **Khi nhận bản tin** |
| Một dòng ở trang **Máy**, nắm vào mấy dấu chấm đầu dòng | Một bước về đúng event, alarm, lệnh hoặc biến đó. Máy được điền sẵn, tham số của lệnh cũng vậy |
| Một bản tin trong **Trace** | Giống như ở trang **Bản tin**, và nói về đúng event hay lệnh đó. **Gửi bản tin** giữ nguyên nội dung đã đi qua link |
| Một máy hoặc một kịch bản ở trang **Project** | **Máy**, **Chạy kịch bản khác** |
| Một link ở trang **Project** | **Kết nối**, hoặc một bước khác về link, ví dụ **Cắt cáp** |
| **Ghi chú (N)** | Một ghi chú |

Thả ở đâu thì kết quả theo đó:

- Chỗ trống: thêm một bước mới. Thả trong khung thì bước thuộc về khung.
- Trên một dây: bước chen vào giữa, các bước phía sau tự dịch ra để có chỗ.
- Trên một cổng: bước được nối vào cổng đó.
- Trên một bước: điền vào ô phù hợp, ví dụ thả event lên **Chờ event**. Không có ô nào phù hợp thì thành bước kế
  tiếp.

Giữ chuột một lúc trên một tab thì tab đó mở ra. Nhờ vậy kéo được một event từ trang **Máy** sang trang **Kịch bản**
trong một lần.

Lô ở đầu trang này gần như chỉ cần kéo thả là xong. Thả lần lượt từng thứ lên bước vừa có, và chọn nó thành gì khi
Studio hỏi:

1. Link, thả lên **Bắt đầu**: **Kết nối**
2. S1F13 ở trang **Bản tin**: **Thiết lập giao tiếp**
3. Biến 2001 LotId ở trang **Máy**: **Định nghĩa report**
4. Event 102 ProcessEnd: **Gắn report vào event**. Report có mã lô đã được điền sẵn.
5. Lại event 102, thả vào cổng **Xong** của bước đó: **Bật/tắt event**
6. Lệnh START: **Gửi lệnh từ xa**, có sẵn tham số LOTID
7. Lại event 102: **Chờ event**
8. **Đạt** ở trang **Các bước**

Nếu kịch bản có biến `lot` thì nó tự nằm vào LOTID và vào LotId của event.

Những gì đã có trên bản vẽ cũng thao tác nhanh được:

- Thả một bước chưa nối dây lên một dây thì bước chen vào giữa dây đó.
- Giữ Ctrl khi thả các bước, ghi chú hoặc khung: bản gốc ở nguyên chỗ cũ, bản sao nằm ở chỗ mới.
- Khi kéo dây, thả ở bất kỳ đâu trên một bước thì dây tự tìm cổng phù hợp.
- Giữ Shift rồi kéo ở chỗ trống, sang phải hoặc xuống dưới: mọi thứ phía sau con trỏ dạt theo, và giữa bản vẽ có thêm
  chỗ. Kéo ngược lại thì chúng xích lại gần.
- Giữ Alt rồi kéo ngang qua các dây thì cắt hết các dây đó.

Mỗi lần thả là một thay đổi: bấm Ctrl+Z một lần là bỏ cả bước, dây của nó và khoảng trống vừa tạo.

## Ghi chú và khung

Bản vẽ còn để cho người khác đọc. Những thứ trong phần này không ảnh hưởng gì tới lúc chạy.

Ghi chú nói vì sao chỗ này lại như vậy. Đưa chuột tới nơi cần ghi rồi bấm phím N, hoặc bấm nút **Ghi chú (N)**,
rồi viết. Bấm ra ngoài hoặc bấm Esc là viết xong, bấm đúp để viết tiếp.

- Bấm N khi chuột đang ở trên một bước thì ghi chú nói về bước đó: bước đi đâu, ghi chú theo tới đó, có một sợi chỉ
  nối hai bên. Thả một ghi chú lên một bước cũng gắn nó vào bước ấy. Trong **Chi tiết**, ô **Nói về bước** cho biết
  đang gắn vào bước nào.
- Kéo góc ghi chú để đổi kích thước. Khi chọn một ghi chú, hàng màu nằm ngay phía trên nó.

Khung gom các bước lại với nhau. Chọn vài bước bằng cách kéo một hình chữ nhật quanh chúng, hoặc giữ Ctrl rồi bấm
từng bước, sau đó bấm Ctrl+G và viết tiêu đề.

- Kéo tiêu đề hoặc đường viền để di chuyển cả khung, mọi thứ bên trong đi theo.
- Thả một bước vào khung thì bước đó thuộc về khung. Muốn đưa ra, chọn khung rồi bấm dấu nhân sau tên bước ở mục
  **Các bước trong khung**.
- Mũi tên cạnh tiêu đề dùng để thu gọn khung. Khi đó chỉ còn một tấm thẻ ghi số bước bên trong. Lúc kịch bản chạy, thẻ
  còn cho thấy các bước đang làm gì và còn chờ bao lâu.
- Bấm Delete khi đang chọn khung chỉ bỏ khung đi, các bước vẫn còn.

## Giá trị có tên

Mã lô thường cần ở nhiều chỗ. Hãy đặt tên cho nó: chọn kịch bản ở trang **Project** rồi thêm một dòng ở mục
**Biến của kịch bản**, ví dụ `lot` với giá trị LOT-001. Từ đó, gõ `$lot` ở ô nào thì ô đó nhận giá trị này.
**Đặt biến** giữ lại một giá trị có được trong lúc chạy, ví dụ lấy từ một report.

## Nhiều việc cùng lúc

- **Chia nhánh song song** đi nhiều ngả cùng lúc, còn **Chờ các nhánh** chỉ đi tiếp khi mọi nhánh đã tới.
- **Khi có event**, **Khi có alarm** và **Khi nhận lệnh từ xa** mở một nhánh riêng mỗi khi việc đó xảy ra.
- **Chạy kịch bản khác** chạy một kịch bản khác của project. Phần nào nhiều kịch bản cùng cần thì chỉ vẽ một
  lần.

## Mọi bản tin khác

Trang **Bản tin** có mọi bản tin của các tiêu chuẩn, kèm ví dụ bằng SML. **Thêm vào kịch bản** biến nó thành
một bước **Gửi bản tin**, và nội dung sửa được ngay tại đó. **Khi nhận bản tin** và **Trả lời** là phía bên
kia.
