using System;
using System.Collections.Generic;

namespace MiriSquat
{
    // 4-3. 아이패드 리모컨 선택 버튼 한 개
    [Serializable]
    public struct RemoteOption
    {
        public string id;
        public string label;

        public RemoteOption(string id, string label)
        {
            this.id = id;
            this.label = label;
        }
    }

    // 4-3. 카운트다운/측정 중 실시간 숫자 정보
    [Serializable]
    public struct RemoteInfo
    {
        public int remain;
        public int count;

        public RemoteInfo(int remain, int count)
        {
            this.remain = remain;
            this.count = count;
        }
    }

    // 4-3. stations/{sid}/ui 고정 JSON 구조 (Unity -> Firebase -> 아이패드)
    [Serializable]
    public class RemoteUiPayload
    {
        public int seq;
        public string step;
        public string title;
        public string sub;
        public List<RemoteOption> options = new List<RemoteOption>();
        public RemoteInfo info = new RemoteInfo(-1, -1);
        public long ts;
    }

    // 4-4. stations/{sid}/input 고정 JSON 구조 (아이패드 -> Firebase -> JS -> Unity OnRemote)
    [Serializable]
    public struct RemoteInputPayload
    {
        public string id;
        public int seq;
        public long ts;
    }
}
