using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Shift
{
    [DisallowMultipleComponent]
    public sealed class RhythmStageResultsSequence : MonoBehaviour
    {
        private const int ReceiptFeedSteps = 8;
        private const float ReceiptPeelSeconds = 0.62f;

        // 말려 올라가는 종이의 각 프레임에서 글씨가 남을 수 있는 평평한 윗부분입니다.
        private static readonly float[] ReceiptInkHeights =
        {
            0f, 0f, 0.02f, 0.16f, 0.30f, 0.44f, 0.57f, 0.70f, 0.81f, 0.90f, 0.94f, 1f
        };

        [SerializeField, Tooltip("결과 화면의 택배 송장입니다.")]
        private GameObject waybill;
        [SerializeField, Tooltip("영수증과 다시하기 스티커를 출력하는 장치입니다.")]
        private RectTransform printer, dispenser;
        [SerializeField, Tooltip("프린터 배출구와 말리는 영수증의 글씨를 가리는 영역입니다.")]
        private RectMask2D receiptAperture, receiptInkMask;
        [SerializeField, Tooltip("영수증이 날아갈 때 글씨와 구분선의 투명도를 조절합니다.")]
        private CanvasGroup receiptInk;
        [SerializeField, Tooltip("출력된 영수증과 다시하기 때 역재생할 종이 그림입니다.")]
        private RawImage receiptPaper, receiptPeel;
        [SerializeField] private RhythmSpriteSheet receiptFrames;
        [SerializeField, Tooltip("영수증이 나온 뒤 표시하는 사원증과 작업 팁입니다.")]
        private GameObject employee, tipNote;
        [SerializeField, Tooltip("스티커가 올라오는 배출구와 글씨가 인쇄되기 전 용지입니다.")]
        private RectTransform dispenserOutlet, blankTab;
        [SerializeField, Tooltip("다시하기 스티커의 한국어와 다른 언어용 그림입니다.")]
        private GameObject koreanSticker, localizedSticker;
        [SerializeField] private Button sticker, cutterButton;
        [SerializeField] private Text retryCaption;
        [SerializeField] private RectTransform carryingHand;
        [SerializeField, Tooltip("스티커가 도착하면 그 위에 붙는 투명 테이프 시트입니다.")]
        private RawImage stickerTape;
        [SerializeField] private RhythmSpriteSheet tapeFrames;
        [SerializeField, Tooltip("다시하기 커터칼의 이동 몸체와 그 안에서 앞으로 나오는 칼날입니다.")]
        private RectTransform cutter, blade, cutterSlider;
        [SerializeField, Tooltip("칼의 바깥 윤곽을 만드는 뒤판, 몸체와 칼날입니다.")]
        private Graphic[] cutterShadowParts;
        [SerializeField, Tooltip("테이프와 닿는 칼날 오른쪽 끝입니다.")]
        private RectTransform bladeContact;
        [SerializeField, Tooltip("포장 테이프 위에서 커터칼이 지나가는 시작과 끝 지점입니다.")]
        private RectTransform cutStart, cutEnd, cutLine;
        [SerializeField, Tooltip("스테이지 로딩의 커터칼과 같은 절개 각도입니다. 단위는 도입니다.")]
        private float retryCutAngle = 23f;
        [SerializeField, Min(0.01f), Tooltip("다시하기 커터칼이 위에서 아래까지 내려오는 시간입니다. 단위는 초입니다.")]
        private float retryCutSeconds = 1.5f;

        private Vector2 printerRest, dispenserRest, stickerRest, cutterRest;
        private Quaternion stickerRotation, cutterRotation;
        private RectTransform ticket;
        private Transform stickerParent;
        private int stickerSibling;
        private Vector2 stickerAnchorMin, stickerAnchorMax, stickerSize;
        private Vector3 stickerScale, cutterScale;
        private bool korean;
        private CutterBladeHover bladeHover;

        internal void Bind(Action retry, Action cutterExtend, Action cutterRetract)
        {
            printerRest = printer.anchoredPosition;
            dispenserRest = dispenser.anchoredPosition;
            ticket = (RectTransform)sticker.transform;
            stickerParent = ticket.parent;
            stickerSibling = ticket.GetSiblingIndex();
            stickerRest = ticket.anchoredPosition;
            stickerRotation = ticket.localRotation;
            stickerAnchorMin = ticket.anchorMin;
            stickerAnchorMax = ticket.anchorMax;
            stickerSize = ticket.sizeDelta;
            stickerScale = ticket.localScale;
            cutterRest = cutter.anchoredPosition;
            cutterRotation = cutter.localRotation;
            cutterScale = cutter.localScale;
            bladeHover = new CutterBladeHover(cutterButton, blade, cutterSlider, blade.anchoredPosition + Vector2.right * 70f,
                106f, cutterExtend, cutterRetract);
            cutterButton.onClick.AddListener(() => retry());
        }

        internal void Prepare(RhythmWords words)
        {
            korean = words.Language == RhythmLanguage.Korean;
            waybill.SetActive(false);
            employee.SetActive(false);
            tipNote.SetActive(false);
            printer.gameObject.SetActive(false);
            dispenser.gameObject.SetActive(false);
            blankTab.gameObject.SetActive(false);
            RestoreStickerPlacement();
            cutter.gameObject.SetActive(false);
            cutter.anchoredPosition = cutterRest;
            cutter.localRotation = cutterRotation;
            cutter.localScale = cutterScale;
            bladeHover.Reset();
            cutterButton.interactable = false;
            sticker.interactable = false;
            carryingHand.gameObject.SetActive(false);
            cutLine.gameObject.SetActive(false);
            ResetReceiptSurface();
            tapeFrames.Show(stickerTape, -1);
        }

        internal IEnumerator ShowWaybill() => RhythmStageBoxView.LandOnBox((RectTransform)waybill.transform, 115f, .20f);

        internal IEnumerator PrintReceipt(RectTransform receipt, Vector2 receiptRest, float feedSeconds, Action printStarted)
        {
            Vector2 hidden = printerRest + Vector2.up * 160f;
            printer.anchoredPosition = hidden;
            printer.gameObject.SetActive(true);
            yield return RhythmStageBoxView.Animate(0.5f, progress =>
                printer.anchoredPosition = Vector2.Lerp(hidden, printerRest, Ease(progress)));

            receipt.anchoredPosition = receiptRest;
            receipt.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            float height = receipt.rect.height;
            float gap = receiptAperture.rectTransform.rect.yMax - (receipt.localPosition.y + receipt.rect.yMax);
            Vector2 printed = receiptRest + Vector2.up * gap;
            Vector2 start = printed + Vector2.up * height;
            receipt.anchoredPosition = start;
            printStarted?.Invoke();

            float stepSeconds = feedSeconds / ReceiptFeedSteps;
            for (int step = 1; step <= ReceiptFeedSteps; step++)
            {
                Vector2 next = printed + Vector2.up * (height * (1f - (float)step / ReceiptFeedSteps));
                yield return RhythmStageBoxView.Animate(stepSeconds * 0.55f, progress =>
                    receipt.anchoredPosition = Vector2.Lerp(start, next, Ease(progress)));
                start = next;
                if (step < ReceiptFeedSteps)
                    yield return new WaitForSecondsRealtime(stepSeconds * 0.45f);
            }
        }

        internal IEnumerator ShowDetails()
        {
            yield return RhythmStageBoxView.LandOnBox((RectTransform)employee.transform, 185f, .25f);
            yield return RhythmStageBoxView.LandOnBox(cutter, 190f, .27f, cutterShadowParts);
            yield return RhythmStageBoxView.LandOnBox((RectTransform)tipNote.transform, 140f, .23f);
        }

        internal IEnumerator SettleReceipt(RectTransform receipt, Vector2 receiptRest)
        {
            Vector2 receiptAtPrinter = receipt.anchoredPosition;
            yield return RhythmStageBoxView.Animate(0.36f, progress =>
            {
                float move = Ease(progress);
                printer.anchoredPosition = printerRest + Vector2.up * (160f * move);
                receipt.anchoredPosition = Vector2.Lerp(receiptAtPrinter, receiptRest, move);
            });
            printer.gameObject.SetActive(false);
        }

        internal void ShowRetryControls()
        {
            koreanSticker.SetActive(korean);
            localizedSticker.SetActive(!korean);
            retryCaption.gameObject.SetActive(!korean);
            cutterButton.interactable = true;
        }

        private void Update()
        {
            if (cutterButton.isActiveAndEnabled && cutterButton.IsInteractable()) bladeHover?.Present();
        }

        internal void LockRetryControls()
        {
            bladeHover.Lock();
            sticker.interactable = false;
            cutterButton.interactable = false;
        }

        internal IEnumerator PrintRetrySticker()
        {
            sticker.interactable = false;
            cutterButton.interactable = false;
            ticket.gameObject.SetActive(false);
            tapeFrames.Show(stickerTape, -1);
            Vector2 hidden = dispenserRest + Vector2.down * 170f;
            dispenser.anchoredPosition = hidden;
            dispenser.gameObject.SetActive(true);
            yield return RhythmStageBoxView.Animate(0.55f, progress =>
                dispenser.anchoredPosition = Vector2.Lerp(hidden, dispenserRest, Ease(progress)));

            Vector2 printedSize = ticket.rect.size;
            float outletWidth = Mathf.Min(blankTab.rect.width, dispenserOutlet.rect.width);
            float outputScale = Mathf.Min(1f, outletWidth / (printedSize.x * stickerScale.x));
            float tabHeight = blankTab.rect.height;
            ShowPaperAtOutlet(blankTab, 0f);
            blankTab.gameObject.SetActive(true);
            yield return RhythmStageBoxView.Animate(0.38f, progress =>
                ShowPaperAtOutlet(blankTab, tabHeight * Ease(progress)));

            ticket.SetParent(dispenserOutlet, false);
            ticket.anchorMin = ticket.anchorMax = new Vector2(0.5f, 0f);
            ticket.sizeDelta = printedSize;
            ticket.localRotation = Quaternion.identity;
            ticket.localScale = stickerScale * outputScale;
            ShowPaperAtOutlet(ticket, tabHeight);
            ticket.gameObject.SetActive(true);
            blankTab.gameObject.SetActive(false);
            yield return new WaitForSecondsRealtime(0.35f);

            float stickerHeight = ticket.rect.height * ticket.localScale.y;
            carryingHand.gameObject.SetActive(true);
            yield return RhythmStageBoxView.Animate(0.28f, progress =>
            {
                ShowPaperAtOutlet(ticket, Mathf.Lerp(tabHeight, stickerHeight + 2f, Ease(progress)));
                HoldSticker(13f);
            });

            Vector3 pickupPosition = ticket.position;
            RestoreStickerPlacement();
            ticket.position = pickupPosition;
            ticket.localRotation = Quaternion.identity;
            Vector3 pickupScale = stickerScale * outputScale;
            ticket.localScale = pickupScale;
            Vector2 start = ticket.anchoredPosition;
            yield return RhythmStageBoxView.Animate(1.75f, progress =>
            {
                float move = Ease(progress);
                float arc = Mathf.Sin(progress * Mathf.PI) * 38f;
                ticket.anchoredPosition = Vector2.Lerp(start, stickerRest, move) + Vector2.up * arc;
                ticket.localRotation = Quaternion.Slerp(Quaternion.identity, stickerRotation, move);
                ticket.localScale = Vector3.Lerp(pickupScale, stickerScale, move);
                HoldSticker(Mathf.Lerp(13f, 50f, move));
                dispenser.anchoredPosition = Vector2.Lerp(dispenserRest, hidden, move);
            });
            dispenser.gameObject.SetActive(false);
            yield return RhythmStageBoxView.Animate(0.33f, progress => tapeFrames.ShowProgress(stickerTape, progress));
            Vector2 handAtSticker = carryingHand.anchoredPosition;
            yield return RhythmStageBoxView.Animate(0.43f, progress =>
                carryingHand.anchoredPosition = handAtSticker + new Vector2(410f, -180f) * Ease(progress));
            carryingHand.gameObject.SetActive(false);
        }

        private static void ShowPaperAtOutlet(RectTransform paper, float exposedHeight) =>
            paper.anchoredPosition = new Vector2(0f, exposedHeight - paper.rect.yMax * paper.localScale.y);

        private void HoldSticker(float angle)
        {
            Rect rect = ticket.rect;
            carryingHand.position = ticket.TransformPoint(new Vector3(rect.xMax - rect.width * 0.12f,
                rect.yMax - rect.height * 0.32f));
            carryingHand.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void RestoreStickerPlacement()
        {
            if (ticket.parent != stickerParent)
            {
                ticket.SetParent(stickerParent, false);
                ticket.SetSiblingIndex(stickerSibling);
            }
            ticket.anchorMin = stickerAnchorMin;
            ticket.anchorMax = stickerAnchorMax;
            ticket.sizeDelta = stickerSize;
            ticket.anchoredPosition = stickerRest;
            ticket.localRotation = stickerRotation;
            ticket.localScale = stickerScale;
        }

        private void ResetReceiptSurface()
        {
            receiptAperture.enabled = true;
            receiptPaper.enabled = true;
            receiptInkMask.enabled = false;
            receiptInkMask.padding = Vector4.zero;
            receiptInk.alpha = 1f;
            receiptFrames.Show(receiptPeel, -1);
        }

        private IEnumerator PeelReceipt(RectTransform receipt)
        {
            Vector2 start = receipt.anchoredPosition;
            Quaternion rotation = receipt.localRotation;
            Vector2 flight = new Vector2(-receipt.rect.width * 0.85f, receipt.rect.height * 0.56f);
            int lastFrame = receiptFrames.LastFrame;
            receiptAperture.enabled = false;
            receiptPaper.enabled = false;
            receiptInkMask.enabled = true;
            yield return RhythmStageBoxView.Animate(ReceiptPeelSeconds, progress =>
            {
                int frame = Mathf.Max(0, lastFrame - Mathf.FloorToInt(progress * (lastFrame + 1)));
                receiptFrames.Show(receiptPeel, frame);
                float flatHeight = ReceiptInkHeights[Mathf.Min(frame, ReceiptInkHeights.Length - 1)];
                receiptInkMask.padding = new Vector4(0f, receipt.rect.height * (1f - flatHeight), 0f, 0f);
                receiptInk.alpha = 1f - Ease(Mathf.InverseLerp(0.22f, 0.67f, progress));
                receipt.anchoredPosition = start + flight * Mathf.Pow(progress, 1.5f);
                receipt.localRotation = rotation * Quaternion.Euler(0f, 0f, 22f * Mathf.InverseLerp(0.67f, 1f, progress));
            });
            receipt.gameObject.SetActive(false);
            ResetReceiptSurface();
        }

        internal IEnumerator CutForRetry(RectTransform receipt, Action cutStarted)
        {
            sticker.interactable = false;
            cutterButton.interactable = false;
            yield return PeelReceipt(receipt);
            yield return bladeHover.ExtendForCut();
            Vector3 start = bladeContact.position;
            Quaternion cuttingRotation = Quaternion.Euler(0f, 0f, retryCutAngle);
            yield return RhythmStageBoxView.Animate(0.24f, progress =>
            {
                float move = Ease(progress);
                cutter.localRotation = Quaternion.Slerp(cutterRotation, cuttingRotation, move);
                cutter.localScale = cutterScale * Mathf.Lerp(1f, RhythmStageBoxView.CuttingScale, move);
                RhythmStageBoxView.PlaceBlade(cutter, bladeContact, Vector3.Lerp(start, cutStart.position, move));
            });
            cutLine.localScale = new Vector3(1f, 0f, 1f);
            cutLine.gameObject.SetActive(true);
            cutStarted?.Invoke();
            yield return RhythmStageBoxView.Animate(retryCutSeconds, progress =>
            {
                float cut = Ease(progress);
                RhythmStageBoxView.PlaceBlade(cutter, bladeContact, Vector3.Lerp(cutStart.position, cutEnd.position, cut));
                cutLine.localScale = new Vector3(1f, cut, 1f);
            });
        }

        private static float Ease(float progress) => Mathf.SmoothStep(0f, 1f, progress);
    }
}
