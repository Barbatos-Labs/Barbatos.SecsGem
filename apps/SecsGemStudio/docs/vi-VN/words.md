# Từ ngữ

## Ai và cái gì

| Từ | Nghĩa là gì |
| --- | --- |
| MES, HOST | Chương trình của nhà máy, là bên ra lệnh. HOST là vai của nó trong SECS/GEM |
| Equipment | Máy sản xuất. SEMI gọi là equipment, tài liệu này gọi là máy |
| Lot (lô) | Các wafer, hoặc các sản phẩm cùng loại, đi cùng nhau qua nhà máy và mang chung một số lô |
| Route (lộ trình) | Các công đoạn mà lô đi qua, mỗi công đoạn ở một máy làm được việc đó. Xem [dây chuyền](line.md) |
| SEMI | Tổ chức ban hành các tiêu chuẩn: E5 là SECS-II, E30 là GEM, E37 là HSMS |

## Trên đường truyền

| Từ | Nghĩa là gì |
| --- | --- |
| HSMS | Cách bản tin đi qua TCP. HSMS-SS là một HOST với một máy |
| Active, passive | Bên chủ động kết nối, và bên chờ |
| Select, SELECTED | Sau khi kết nối, hai đầu đồng ý nói chuyện. Trước đó không bản tin nào đi qua được |
| Linktest | “Bên đó còn không?” |
| Device id | Một con số mà hai đầu phải giống nhau |
| T3 tới T8 | Chờ bao lâu, và chờ cái gì. Xem [các timer](faults.md) |

## Trong một bản tin

| Từ | Nghĩa là gì |
| --- | --- |
| SECS-II | Bản tin có hình dạng thế nào và mang ý nghĩa gì |
| S2F41 | Stream 2, function 41. Stream là chủ đề. Function lẻ là hỏi, function chẵn ngay sau đó là trả lời |
| W | “Tôi cần câu trả lời” |
| SML | Bản tin viết thành chữ, cho người đọc |
| Item | Một giá trị trong bản tin, hoặc một danh sách giá trị. Mỗi item có kiểu riêng, như ASCII hay U4 |

## Máy có những gì

| Từ | Nghĩa là gì |
| --- | --- |
| VID | Số của một biến. SVID thì hỏi lúc nào cũng được, DVID thì đi kèm event |
| ECID | Số của một hằng số, đặt lại được |
| CEID | Số của một event |
| RPTID | Số của một report: các biến được gửi cùng nhau |
| ALID, ALCD | Số của một alarm, và alarm đang báo hay đã hết |
| RCMD | Tên một lệnh, ví dụ START |
| HCACK | Máy trả lời thế nào với một lệnh. 0: đã làm. 4: sẽ làm, và có event báo khi xong. Các số khác: không làm |
| On-line, local và remote | Máy có đang nói chuyện với HOST không, và người đứng máy hay HOST đang điều khiển |
