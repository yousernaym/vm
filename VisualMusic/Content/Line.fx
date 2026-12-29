#include "notestyle.fx"

// Input parameters

float Radius;
int LineType;
float3 WorldPos;
float HlSize;
float InnerHlSize;
bool Border;
float2 TessellationViewportSize;

struct PatchVSInput
{
	float3 center : POSITION0;
	float4 texCoords : TEXCOORD0;
	float4 texCoords2 : TEXCOORD1;
	float4 patchData : TEXCOORD2;
	float4 endpointTangents : TEXCOORD3;
};

struct PatchControlPoint
{
	float3 center : BEZIERPOS;
	float4 texCoords : TEXCOORD0;
	float4 texCoords2 : TEXCOORD1;
	float4 patchData : TEXCOORD2;
	float4 endpointTangents : TEXCOORD3;
};

struct PatchConstants
{
	float edgeTess[4] : SV_TessFactor;
	float insideTess[2] : SV_InsideTessFactor;
};

struct LineOutput
{
	float4 pos : SV_POSITION;
	float3 normal : TEXCOORD1;
	float3 center : POSITION1;
	float3 rawPos : POSITION2;
	float2 normPos : POSITION3;
	float2 worldSize : POSITION4;
	float2 texCoords : TEXCOORD0;
	float2 texCoords2 : TEXCOORD2;
	float capAmount : TEXCOORD3;
	float edgeBlurMask : TEXCOORD4;
	float3 roundJoinCoords : TEXCOORD5;
	float2 joinArmIn : TEXCOORD6;
	float2 joinArmOut : TEXCOORD7;
};

struct LegacyVSInput
{
	float3 pos : POSITION0;
	float3 normal : NORMAL0;
	float3 center : POSITION1;
	float2 normPos : POSITION2;
	float2 texCoords : TEXCOORD0;
	float2 texCoords2 : TEXCOORD1;
	float noteLength : TEXCOORD2;
};

LineOutput LegacyVS(LegacyVSInput input)
{
	// This is the pre-hardware-tessellation path. The CPU-expanded vertices stay
	// resident beside the patches so Ctrl+Shift+H can switch without rebuilding.
	float3 center = input.center;
	center.x *= VertWidthScale;

	float3 normal = input.normal;
	normal.y *= VertWidthScale;
	normal = normalize(normal);

	float side = input.normPos.y * 2 - 1;
	float3 offset = LineType == 1 ? float3(side, 0, 0) : normal * side;
	offset *= Radius;

	float3 rawPos = center + offset;
	LineOutput output;
	output.normal = normal;
	output.center = center;
	output.rawPos = rawPos;
	output.normPos = input.normPos;
	output.worldSize = float2(input.noteLength * VertWidthScale, Radius * 2);
	output.pos = float4(rawPos.xy, 0, 1);
	output.pos = wvpTransform(output.pos, 1);
	output.texCoords = input.texCoords - TexScrollOffset;
	output.texCoords2 = input.texCoords2 - TexScrollOffset2;
	output.capAmount = 0;
	output.edgeBlurMask = 1;
	output.roundJoinCoords = float3(0, 0, 0);
	output.joinArmIn = float2(0, 0);
	output.joinArmOut = float2(0, 0);
	return output;
}

PatchControlPoint PatchVS(PatchVSInput input)
{
	PatchControlPoint output;
	output.center = input.center;
	output.texCoords = input.texCoords;
	output.texCoords2 = input.texCoords2;
	output.patchData = input.patchData;
	output.endpointTangents = input.endpointTangents;
	return output;
}

float2 projectScaledToPixels(float3 center)
{
	float4 clipPosition = float4(center, 1);
	clipPosition = wvpTransform(clipPosition, 1);
	float safeW = abs(clipPosition.w) < 0.00001f
		? (clipPosition.w < 0 ? -0.00001f : 0.00001f)
		: clipPosition.w;
	return clipPosition.xy / safeW * TessellationViewportSize * 0.5f;
}

float2 projectToPixels(float3 center)
{
	center.x *= VertWidthScale;
	return projectScaledToPixels(center);
}

float3 evaluateBezierPosition(float3 p0, float3 p1, float3 p2, float3 p3, float t)
{
	float s = 1 - t;
	return p0 * (s * s * s)
		+ p1 * (3 * s * s * t)
		+ p2 * (3 * s * t * t)
		+ p3 * (t * t * t);
}

float3 evaluateBezierTangent(float3 p0, float3 p1, float3 p2, float3 p3, float t)
{
	float s = 1 - t;
	return (p1 - p0) * (3 * s * s)
		+ (p2 - p1) * (6 * s * t)
		+ (p3 - p2) * (3 * t * t);
}

float3 evaluateBezierSecondDerivative(float3 p0, float3 p1, float3 p2, float3 p3, float t)
{
	return 6 * ((1 - t) * (p2 - 2 * p1 + p0)
		+ t * (p3 - 2 * p2 + p1));
}

float2 projectLineEdgeToPixels(float3 center, float3 tangent, float side)
{
	center.x *= VertWidthScale;
	tangent.x *= VertWidthScale;
	float tangentLength = length(tangent.xy);
	float2 normal = tangentLength < 0.000001f
		? float2(0, 1)
		: float2(-tangent.y, tangent.x) / tangentLength;
	center.xy += normal * side * Radius;
	return projectScaledToPixels(center);
}

float distanceToLine(float2 position, float2 start, float2 end)
{
	float2 chord = end - start;
	float lineLength = length(chord);
	if (lineLength < 0.0001f)
		return length(position - start);
	return abs(chord.x * (start.y - position.y) - (start.x - position.x) * chord.y) / lineLength;
}

PatchConstants PatchConstantFunction(InputPatch<PatchControlPoint, 4> patch)
{
	PatchConstants output;
	float roundJoin = LineType == 0 && patch[0].patchData.z > 1.5f ? 1 : 0;
	if (roundJoin > 0)
	{
		// The join is a bounding quad clipped per pixel to the two thick arm
		// segments. Extra hull tessellation cannot improve that boundary.
		output.edgeTess[0] = 1;
		output.edgeTess[1] = 1;
		output.edgeTess[2] = 1;
		output.edgeTess[3] = 1;
		output.insideTess[0] = 1;
		output.insideTess[1] = 1;
		return output;
	}

	float2 p0 = projectToPixels(patch[0].center);
	float2 p1 = projectToPixels(patch[1].center);
	float2 p2 = projectToPixels(patch[2].center);
	float2 p3 = projectToPixels(patch[3].center);
	float flatness = max(distanceToLine(p1, p0, p3), distanceToLine(p2, p0, p3));

	// Centerline flatness alone under-tessellates a wide line when viewport-width
	// scaling squeezes its centers into an almost vertical chord.  Its normal can
	// still rotate substantially, so measure both rendered edges as well.  This
	// keeps bends round without rebuilding the patch buffer for the current view.
	if (LineType == 0)
	{
		float3 center0 = patch[0].center;
		float3 center1 = evaluateBezierPosition(patch[0].center, patch[1].center,
			patch[2].center, patch[3].center, 1.0f / 3.0f);
		float3 center2 = evaluateBezierPosition(patch[0].center, patch[1].center,
			patch[2].center, patch[3].center, 2.0f / 3.0f);
		float3 center3 = patch[3].center;
		float3 tangent0 = float3(patch[0].endpointTangents.xy, 0);
		float3 tangent1 = evaluateBezierTangent(patch[0].center, patch[1].center,
			patch[2].center, patch[3].center, 1.0f / 3.0f);
		float3 tangent2 = evaluateBezierTangent(patch[0].center, patch[1].center,
			patch[2].center, patch[3].center, 2.0f / 3.0f);
		float3 tangent3 = float3(patch[0].endpointTangents.zw, 0);

		float2 edge0 = projectLineEdgeToPixels(center0, tangent0, -1);
		float2 edge1 = projectLineEdgeToPixels(center1, tangent1, -1);
		float2 edge2 = projectLineEdgeToPixels(center2, tangent2, -1);
		float2 edge3 = projectLineEdgeToPixels(center3, tangent3, -1);
		flatness = max(flatness,
			max(distanceToLine(edge1, edge0, edge3), distanceToLine(edge2, edge0, edge3)));

		edge0 = projectLineEdgeToPixels(center0, tangent0, 1);
		edge1 = projectLineEdgeToPixels(center1, tangent1, 1);
		edge2 = projectLineEdgeToPixels(center2, tangent2, 1);
		edge3 = projectLineEdgeToPixels(center3, tangent3, 1);
		flatness = max(flatness,
			max(distanceToLine(edge1, edge0, edge3), distanceToLine(edge2, edge0, edge3)));
	}
	float startCap = LineType == 0
		&& patch[0].patchData.z > 0.5f && patch[0].patchData.z < 1.5f ? 1 : 0;
	float endCap = LineType == 0 && patch[0].patchData.w > 0.5f ? 1 : 0;
	float segments = max(ceil(sqrt(max(flatness, 0) / 0.25f)), 1);
	// Reserve one u interval for each cap. The remaining intervals retain the
	// adaptive centerline/edge density of the curve itself.
	segments = clamp(segments + startCap + endCap, 1, 64);

	// u follows the curve and v crosses its width.  The v==0 and v==1 edges
	// therefore receive the adaptive curve factor. Caps are clipped analytically
	// from a one-interval rectangle, so they need no subdivision across the width.
	output.edgeTess[0] = 1;
	output.edgeTess[1] = segments;
	output.edgeTess[2] = 1;
	output.edgeTess[3] = segments;
	output.insideTess[0] = segments;
	output.insideTess[1] = 1;
	return output;
}

[domain("quad")]
[partitioning("integer")]
[outputtopology("triangle_cw")]
[outputcontrolpoints(4)]
[patchconstantfunc("PatchConstantFunction")]
[maxtessfactor(64.0)]
PatchControlPoint HS(InputPatch<PatchControlPoint, 4> patch,
	uint controlPointId : SV_OutputControlPointID)
{
	return patch[controlPointId];
}

float3 evaluatePosition(const OutputPatch<PatchControlPoint, 4> patch, float t)
{
	return evaluateBezierPosition(patch[0].center, patch[1].center,
		patch[2].center, patch[3].center, t);
}

float3 evaluateTangent(const OutputPatch<PatchControlPoint, 4> patch, float t)
{
	return evaluateBezierTangent(patch[0].center, patch[1].center,
		patch[2].center, patch[3].center, t);
}

float3 evaluateSecondDerivative(const OutputPatch<PatchControlPoint, 4> patch, float t)
{
	return evaluateBezierSecondDerivative(patch[0].center, patch[1].center,
		patch[2].center, patch[3].center, t);
}

float4 evaluateTexCoords(const OutputPatch<PatchControlPoint, 4> patch, float t, bool second)
{
	float s = 1 - t;
	float4 p0 = second ? patch[0].texCoords2 : patch[0].texCoords;
	float4 p1 = second ? patch[1].texCoords2 : patch[1].texCoords;
	float4 p2 = second ? patch[2].texCoords2 : patch[2].texCoords;
	float4 p3 = second ? patch[3].texCoords2 : patch[3].texCoords;
	return p0 * (s * s * s)
		+ p1 * (3 * s * s * t)
		+ p2 * (3 * s * t * t)
		+ p3 * (t * t * t);
}

// texCoords pack the mapping as (coordinate on the centerline, offset to the v==1 edge).
// crossSection is the signed cross-section position in radii - the same value the
// silhouette uses, so a curvature-clamped inner edge stays on its texel.
float2 unpackTexCoords(float4 packed, float crossSection)
{
	return packed.xy + packed.zw * crossSection;
}

float4 evaluatePatchData(const OutputPatch<PatchControlPoint, 4> patch, float t)
{
	float s = 1 - t;
	return patch[0].patchData * (s * s * s)
		+ patch[1].patchData * (3 * s * s * t)
		+ patch[2].patchData * (3 * s * t * t)
		+ patch[3].patchData * (t * t * t);
}

[domain("quad")]
LineOutput DS(PatchConstants constants, float2 domainLocation : SV_DomainLocation,
	const OutputPatch<PatchControlPoint, 4> patch)
{
	float roundJoin = LineType == 0 && patch[0].patchData.z > 1.5f ? 1 : 0;
	if (roundJoin > 0)
	{
		float2 joinCoords = domainLocation * 2 - 1;
		float3 center = patch[0].center;
		center.x *= VertWidthScale;
		float4 patchData = patch[0].patchData;
		float2 armIn = patch[0].endpointTangents.xy;
		armIn.x *= VertWidthScale;
		float2 armOut = patch[0].endpointTangents.zw;
		armOut.x *= VertWidthScale;
		// Round join is the outer circular sector only. Size it to the local stem
		// (the arms' projected X extent) so a diagonal overlap cannot grow a
		// mushroom brim, then expand back toward that stem once the arms are a
		// single vertical stroke. Open bends keep one line-radius.
		float nInX = abs(armIn.y) / max(length(armIn), 0.000001f);
		float nOutX = abs(armOut.y) / max(length(armOut), 0.000001f);
		float stemLeft = min(armIn.x - Radius * nInX, armOut.x - Radius * nOutX);
		float stemRight = max(armIn.x + Radius * nInX, armOut.x + Radius * nOutX);
		float stemHalf = 0.5f * (stemRight - stemLeft);
		// The stem straddles the join only when both notes are equally far from the
		// turn. Otherwise the arm with less horizontal reach shifts it sideways, so
		// the cap has to follow: sizing it from the stem span while leaving it on
		// the join point hangs a rectangular shelf off the short side.
		float stemCenter = 0.5f * (stemLeft + stemRight);
		float armSpan = max(abs(armIn.x), abs(armOut.x));
		// Open bends (viewport width 6–14) keep a several-radius span. High zoom
		// collapses that span so the arms read as one stem; the cap must then
		// match the stem, including at the UI maximum (1024 QN).
		float stacked = 1 - smoothstep(Radius * 0.15f, Radius * 0.8f, armSpan);
		float outerRadius = Radius;
		float outerCenter = 0;
		if (stemHalf > Radius * 0.05f)
		{
			if (stemHalf < Radius)
			{
				outerRadius = stemHalf;
				outerCenter = stemCenter;
			}
			else
			{
				outerRadius = lerp(Radius, stemHalf, stacked);
				outerCenter = lerp(0, stemCenter, stacked);
			}
		}
		float2 joinOffset = float2(outerCenter, 0) + joinCoords * outerRadius;
		float3 rawPos = center + float3(joinOffset, 0);
		// The join is a disk, not a swept cross-section, so map each of its points back onto
		// the incoming arm's frame and continue that arm's own texture rate. armIn already
		// reaches one line-radius back along the arm, which makes it the right secant twice
		// over: its direction is the stroke as rendered - the curve's tangent at an extremum
		// is flattened to horizontal by GetHardwareCurveTangent, which is why the disk's
		// texture used to read as a horizontal line - and its projected length is at least a
		// radius, so the disk cannot outrun the density the arm beside it shows. Control
		// point 1 carries the texture change over exactly that secant; an analytic join has
		// no other use for those slots.
		float armLengthSquared = dot(armIn, armIn);
		bool armIsMeasurable = armLengthSquared > 0.000000000001f;
		float2 strokeDir = armIsMeasurable ? -armIn * rsqrt(armLengthSquared) : float2(1, 0);
		float2 strokeNormal = float2(-strokeDir.y, strokeDir.x);
		float joinCrossSection = dot(joinOffset, strokeNormal) / max(Radius, 0.000001f);
		float joinAdvance = armIsMeasurable
			? dot(joinOffset, strokeDir) / max(sqrt(armLengthSquared), Radius)
			: 0;
		float2 texCoords = unpackTexCoords(patch[0].texCoords, joinCrossSection)
			+ patch[1].texCoords.xy * joinAdvance;
		float2 texCoords2 = unpackTexCoords(patch[0].texCoords2, joinCrossSection)
			+ patch[1].texCoords2.xy * joinAdvance;

		LineOutput output;
		output.normal = float3(0, 1, 0);
		output.center = center;
		output.rawPos = rawPos;
		output.normPos = float2(patchData.x, domainLocation.y);
		output.worldSize = float2(patchData.y * VertWidthScale, Radius * 2);
		output.pos = float4(rawPos.xy, 0, 1);
		output.pos = wvpTransform(output.pos, 1);
		output.texCoords = texCoords - TexScrollOffset;
		output.texCoords2 = texCoords2 - TexScrollOffset2;
		output.capAmount = -1;
		// Interior join pixels overlay the stroke arms. Blurring this disk's edge
		// would darken those overlapping pixels (the join is drawn first) and make
		// the inner silhouette look like a hole to the coverage tests.
		output.edgeBlurMask = 0;
		output.roundJoinCoords = float3(outerRadius - Radius, stacked, outerCenter);
		output.joinArmIn = armIn;
		output.joinArmOut = armOut;
		return output;
	}

	float startCap = LineType == 0
		&& patch[0].patchData.z > 0.5f && patch[0].patchData.z < 1.5f ? 1 : 0;
	float endCap = LineType == 0 && patch[0].patchData.w > 0.5f ? 1 : 0;
	float tessellatedIntervals = max(constants.insideTess[0], 1);
	float startCapSpan = startCap / tessellatedIntervals;
	float endCapSpan = endCap / tessellatedIntervals;
	float curveSpan = max(1 - startCapSpan - endCapSpan, 0.000001f);
	float curveT = saturate((domainLocation.x - startCapSpan) / curveSpan);
	float capAmount = 0;
	float capDirection = 0;
	if (startCap > 0 && domainLocation.x < startCapSpan)
	{
		capAmount = 1 - domainLocation.x / startCapSpan;
		capDirection = -1;
	}
	else if (endCap > 0 && domainLocation.x > 1 - endCapSpan)
	{
		capAmount = (domainLocation.x - (1 - endCapSpan)) / endCapSpan;
		capDirection = 1;
	}
	float sideT = domainLocation.y;
	float side = sideT * 2 - 1;
	float3 center = evaluatePosition(patch, curveT);
	float3 tangent = evaluateTangent(patch, curveT);
	// The texture coordinates are a Bezier over this patch's own parameter, so the cap
	// extrapolation below has to measure distance with the patch derivative, not with
	// the seam-carrying endpoint tangent substituted a few lines down.
	float2 patchTangent = tangent.xy;
	float3 secondDerivative = evaluateSecondDerivative(patch, curveT);
	// Each connected patch uses the preceding patch's final cross-section at the
	// shared endpoint. This also spans duplicate MIDI notes, whose zero-duration
	// curve interval is skipped by the CPU builder.
	if (curveT <= 0.000001f)
		tangent.xy = patch[0].endpointTangents.xy;
	else if (curveT >= 0.999999f)
		tangent.xy = patch[0].endpointTangents.zw;
	center.x *= VertWidthScale;
	tangent.x *= VertWidthScale;
	patchTangent.x *= VertWidthScale;
	secondDerivative.x *= VertWidthScale;
	float3 tangentDirection = normalize(tangent);
	float3 normal = normalize(float3(-tangent.y, tangent.x, 0));

	float3 offset;
	float edgeBlurMask = 1;
	if (LineType == 1)
	{
		// A horizontal ribbon otherwise collapses to a zero-area surface.  Match
		// the old one-pixel LineList fallback with a sub-pixel vertical span.
		float horizontalFallback = saturate(1 - abs(normal.x) * 1000) * 0.5f;
		offset = float3(side * Radius, side * horizontalFallback, 0);
	}
	else
	{
		float signedOffset = side * Radius;
		// A normal-offset strip folds over itself when the requested inner radius
		// exceeds the centerline's local radius of curvature. Clamp only that inner
		// side to the curvature center; this closes the cusp while retaining the full
		// outer width. Endpoint-cap patches stay full width for a seamless capsule.
		if (startCap == 0 && endCap == 0)
		{
			float tangentLengthSquared = dot(tangent.xy, tangent.xy);
			if (tangentLengthSquared > 0.0000000001f)
			{
				float signedCurvature = (tangent.x * secondDerivative.y
					- tangent.y * secondDerivative.x)
					/ (tangentLengthSquared * sqrt(tangentLengthSquared));
				if (Radius * abs(signedCurvature) > 0.8f)
					edgeBlurMask = 0;
				if (signedOffset * signedCurvature > 0 && abs(signedCurvature) > 0.000001f)
				{
					float maxInnerOffset = 0.8f / abs(signedCurvature);
					if (abs(signedOffset) > maxInnerOffset)
					{
						signedOffset = sign(signedOffset) * maxInnerOffset;
						edgeBlurMask = 0;
						// The clamp moves this vertex off the cross-section position the
						// domain asked for, so report where it actually landed. normPos.y
						// is read as "distance from the centerline along the normal" (note
						// style modulation, cap clipping, edge blur); leaving it at the
						// unclamped domain value stretches that coordinate over a shorter
						// cross-section and notches every modulation gradient at a bend.
						sideT = signedOffset / Radius * 0.5f + 0.5f;
					}
				}
			}
		}
		offset = normal * signedOffset;
		// Extend a rectangle by one radius. The pixel shader clips this cap region
		// to a semicircle, avoiding a faceted arc or degenerate fan triangles.
		offset += tangentDirection * capDirection * capAmount * Radius;
	}

	float3 rawPos = center + offset;
	float4 packedTexCoords = evaluateTexCoords(patch, curveT, false);
	float4 packedTexCoords2 = evaluateTexCoords(patch, curveT, true);
	// A cap is a rectangle pushed one radius past the end of the curve's parameter range,
	// where curveT is pinned to 0 or 1. Continue the texture across it at the rate the
	// stroke beside it actually shows on screen: a secant of about one radius (clamped to
	// this patch), measured in the same scaled space the cap is drawn in. The instantaneous
	// derivative cannot stand in for that - GetHardwareCurveTangent flattens the tangent at
	// an extremum and at a note's stop, exactly the ends that carry a cap, so dividing by it
	// repeated the whole texture many times across the semicircle. Never advance by more
	// than the secant itself covers either: under a squeezed track view one radius of screen
	// space is worth many note lengths of curve parameter, and the cap would out-repeat the
	// stroke it belongs to.
	float capSecantT = clamp(Radius / max(length(patchTangent), 0.000001f), 0.02f, 1);
	float capSampleT = saturate(curveT - capDirection * capSecantT);
	float3 capSecantCenter = evaluatePosition(patch, capSampleT);
	capSecantCenter.x *= VertWidthScale;
	float capSecantLength = max(length(center.xy - capSecantCenter.xy), 0.000001f);
	float capAdvance = capAmount * min(Radius / capSecantLength, 1);
	float crossSection = sideT * 2 - 1;
	float4 patchData = evaluatePatchData(patch, curveT);

	LineOutput output;
	output.normal = normal;
	output.center = center;
	output.rawPos = rawPos;
	output.normPos = float2(patchData.x, sideT);
	output.worldSize = float2(patchData.y * VertWidthScale, Radius * 2);
	output.pos = float4(rawPos.xy, 0, 1);
	output.pos = wvpTransform(output.pos, 1);
	output.texCoords = unpackTexCoords(packedTexCoords, crossSection)
		+ (packedTexCoords.xy - evaluateTexCoords(patch, capSampleT, false).xy) * capAdvance
		- TexScrollOffset;
	output.texCoords2 = unpackTexCoords(packedTexCoords2, crossSection)
		+ (packedTexCoords2.xy - evaluateTexCoords(patch, capSampleT, true).xy) * capAdvance
		- TexScrollOffset2;
	output.capAmount = capAmount;
	output.edgeBlurMask = LineType == 0 ? edgeBlurMask : 1;
	output.roundJoinCoords = float3(0, 0, 0);
	output.joinArmIn = float2(0, 0);
	output.joinArmOut = float2(0, 0);
	return output;
}

float signedCbrt(float x)
{
	float a = abs(x);
	return a < 1e-20f ? 0.0f : sign(x) * pow(a, 1.0f / 3.0f);
}

// Distance from q to the horizontal-tangent half-parabola C(u) = (arm.x * u, arm.y * u^2)
// for u >= 0. Because the curve is scale-invariant in the sample height along the parabola,
// a join baked at one LineWidth still traces the same centerline after LineWidth or
// ViewWidthQn changes.
float distToHalfParabola(float2 q, float2 arm)
{
	// Stationary points of |C(u) - q|^2 solve:
	//   2 * ay^2 * u^3 + (ax^2 - 2 * ay * q.y) * u - ax * q.x = 0.
	float ax = arm.x;
	float ay = arm.y;
	float a = 2.0f * ay * ay;
	float b = ax * ax - 2.0f * ay * q.y;
	float c = -ax * q.x;
	float bestDistSq = dot(q, q); // u = 0 endpoint (the extremum itself)

	// Nearly-linear regime (including ay == 0): avoids p3^3 overflow and Cardano
	// cancellation while reaching full float32 accuracy in one Newton step.
	if (b > 1e-12f)
	{
		float u0 = -c / b;
		if (a * u0 * u0 < 1e-3f * b)
		{
			float df = 3.0f * a * u0 * u0 + b;
			float u = u0 - ((a * u0 * u0 + b) * u0 + c) / df;
			u = max(u, 0.0f);
			float2 d = float2(ax * u, ay * u * u) - q;
			return sqrt(max(min(bestDistSq, dot(d, d)), 0.0f));
		}
	}
	if (a < 1e-12f)
		return sqrt(max(bestDistSq, 0.0f));

	float p = b / a;
	float r = c / a;
	float p3 = p / 3.0f;
	float r2 = r * 0.5f;
	float p3Cube = p3 * p3 * p3;
	float disc = r2 * r2 + p3Cube;

	if (disc >= 0.0f)
	{
		float sq = sqrt(disc);
		float u = signedCbrt(-r2 + sq) + signedCbrt(-r2 - sq);
		float df = 3.0f * a * u * u + b;
		if (abs(df) > 1e-12f)
			u -= ((a * u * u + b) * u + c) / df;
		u = max(u, 0.0f);
		float2 d = float2(ax * u, ay * u * u) - q;
		bestDistSq = min(bestDistSq, dot(d, d));
	}
	else
	{
		float rho = sqrt(max(-p3Cube, 0.0f));
		float cosPhi = clamp(-r2 / max(rho, 1e-20f), -1.0f, 1.0f);
		float phi3 = acos(cosPhi) / 3.0f;
		float m = 2.0f * sqrt(max(-p3, 0.0f));

		float u0 = max(m * cos(phi3), 0.0f);
		float2 d0 = float2(ax * u0, ay * u0 * u0) - q;
		bestDistSq = min(bestDistSq, dot(d0, d0));

		float u1 = max(m * cos(phi3 + 2.09439510f), 0.0f);
		float2 d1 = float2(ax * u1, ay * u1 * u1) - q;
		bestDistSq = min(bestDistSq, dot(d1, d1));

		float u2 = max(m * cos(phi3 + 4.18879020f), 0.0f);
		float2 d2 = float2(ax * u2, ay * u2 * u2) - q;
		bestDistSq = min(bestDistSq, dot(d2, d2));
	}
	return sqrt(max(bestDistSq, 0.0f));
}

float4 PS(in LineOutput IN) : COLOR0
{
	float3 lightingNormal;
	if (LineType == 1) //Ribbon
	{
		if (IN.normal.x > 0)
			IN.normal *= -1;
		if (abs(IN.normal.x) < 0.000001f)
			IN.normal.y = 1;
		lightingNormal = lerp(IN.normal, float3(0, 0, 1), abs(IN.normal.x));
	}
	else
		lightingNormal = float3(0, 0, 1);
				
	lightingNormal = normalize(lightingNormal);
    float4 color = getPixelColor(Color, IN.texCoords, IN.texCoords2);
		
	float2 joinOffset = IN.rawPos.xy - IN.center.xy;
	float2 normPos = IN.normPos;
	float side = normPos.y * 2 - 1;
	float normDistFromCenter = abs(side);
	bool clipDiscard = false;
	if (IN.capAmount < -0.5f)
	{
		// Exterior circular sector plus, once the arms stack, a rectangular stem
		// plug on the inner side. A full inner disk pinches below the equator
		// (mushroom). Leaving the inner empty reveals the curvature-clamped neck
		// (same brim). Open bends keep the inner empty so the arch stays hollow.
		// Both regions are measured from the cap's center on the stem, not from
		// the join point the arms meet at.
		float2 shiftedOffset = joinOffset;
		shiftedOffset.x -= IN.roundJoinCoords.z;
		float d = length(shiftedOffset);
		float2 inward = IN.joinArmIn + IN.joinArmOut;
		bool inner = length(inward) > 0.000001f && dot(shiftedOffset, inward) > 0;
		float outerRadius = Radius + IN.roundJoinCoords.x;
		float stacked = saturate(IN.roundJoinCoords.y);
		if (outerRadius < 0.0001f)
		{
			clipDiscard = true;
		}
		else
		{
			float clipDist = d / outerRadius;
			if (inner)
			{
				if (stacked < 0.5f
					|| abs(shiftedOffset.x) >= outerRadius
					|| abs(shiftedOffset.y) > outerRadius)
					clipDiscard = true;
				if (stacked >= 0.5f)
					clipDist = abs(shiftedOffset.x) / outerRadius;
			}
			else if (clipDist >= 1)
			{
				clipDiscard = true;
			}

			// Report distance from the incoming/outgoing centerline curves rather than
			// the bounding quad's vertical domainLocation.y or a single point at the
			// extremum, so edge modulation matches the swept arms seamlessly on both
			// open bends and stacked vertical turns. Defer clip discards until after
			// modulate() so fwidth(normPos) stays valid across helper lanes.
			float safeRadius = max(Radius, 0.000001f);
			float2 qNorm = joinOffset / safeRadius;
			float2 armInNorm = IN.joinArmIn / safeRadius;
			float2 armOutNorm = IN.joinArmOut / safeRadius;
			float curveDist = min(
				distToHalfParabola(qNorm, armInNorm),
				distToHalfParabola(qNorm, armOutNorm));
			normDistFromCenter = min(curveDist, clipDist);
			float outwardSign = inward.y < 0 ? 1.0f : -1.0f;
			bool insideIn = qNorm.x <= 0
				&& (qNorm.y * outwardSign) * (armInNorm.x * armInNorm.x)
					< (armInNorm.y * outwardSign) * (qNorm.x * qNorm.x);
			bool insideOut = qNorm.x >= 0
				&& (qNorm.y * outwardSign) * (armOutNorm.x * armOutNorm.x)
					< (armOutNorm.y * outwardSign) * (qNorm.x * qNorm.x);
			float sideSign = (insideIn || insideOut) ? -outwardSign : outwardSign;
			normPos.y = 0.5f + sideSign * 0.5f * normDistFromCenter;
		}
	}
	else if (IN.capAmount > 0)
	{
		normDistFromCenter = sqrt(side * side + IN.capAmount * IN.capAmount);
		if (normDistFromCenter > 1)
			clipDiscard = true;
	}

	IN.rawPos.x -= SongPos;
	color = modulate(normPos, IN.worldSize, color, lightingNormal, IN.rawPos);
	if (clipDiscard)
		discard;
	if (IN.edgeBlurMask > 0.999f)
		color = blurEdgeDistance(color, normDistFromCenter);
	// Overlapping stroke parts are resolved by a first-fragment-wins stencil, so a
	// fragment that blends nothing must not claim the pixel. The DiscardAtOnce pass
	// already drops these; the second pass used to keep them, letting a modulated-out
	// round join (its normPos.x is pinned to the note end, so a distance modulation
	// blacks out its whole stem plug) win over the arm underneath it and cut that
	// arm's soft edge back to the opaque pass — a hard shelf across the stroke where
	// the plug ends.
	if (!any(color))
		discard;
    return color;
}


technique LineHardware
{
	pass
	{
		VertexShader = compile vs_5_0 PatchVS();
		HullShader = compile hs_5_0 HS();
		DomainShader = compile ds_5_0 DS();
		PixelShader  = compile ps_5_0 PS();
	}   

}

technique LineLegacy
{
	pass
	{
		VertexShader = compile vs_5_0 LegacyVS();
		PixelShader  = compile ps_5_0 PS();
	}
}

//Highlights------------------------------

struct HlVSInput
{
	float3 pos : POSITION0;
};

struct HlVSOutput
{
	float4 pos : POSITION0;
	float3 rawPos : POSITION1;
    float4 color : COLOR0;
    float4 hlColor : COLOR1;
};

void HlVS(in HlVSInput IN, out HlVSOutput OUT)
{
	OUT.rawPos = IN.pos.xyz;
	OUT.pos = float4(IN.pos.xy, 0, 1);
	OUT.pos = wvpTransform(OUT.pos, 1);
    OUT.color = HslaToRgba(Color);
    OUT.hlColor = HslaToRgba(HlColor);
}

float ClipPercent;
float ArrowLength;
float3 Side1Normal;
float3 Side2Normal;
float3 ArrowDir;
float3 ArrowStart;
float3 ArrowEnd;
float DistToCenter;

void ArrowPS(out float4 color : COLOR0, in HlVSOutput IN)
{
	float distFromBottom = abs(dot(IN.rawPos - ArrowStart, ArrowDir));
	float distFromSide1 = abs(dot(IN.rawPos - ArrowEnd, Side1Normal));
	float distFromSide2 = abs(dot(IN.rawPos - ArrowEnd, Side2Normal));
	float dist = min(distFromBottom, distFromSide1);
	dist = min(dist, distFromSide2);
	float normDistFromBorder = dist / DistToCenter;

	float lum;
	if (Border)
	{
		float distFromInnerEdge = dist - ClipPercent * DistToCenter;
		lum = saturate(distFromInnerEdge / BlurredEdge);
		//float lum2 = saturate(1 - abs(distFromInnerEdge / BlurredEdge));
		float lum2 = saturate(1 - abs((dist - BlurredEdge) / BlurredEdge));
		lum = max(lum, lum2);

		color = IN.hlColor * lum;
	}
	else
	{
		if (normDistFromBorder > ClipPercent)
			color = IN.hlColor;
		else
			color = IN.color;
		lum = saturate(dist / BlurredEdge);
		color *= lum;
	}
	color.a = 0;
    color *= SongFade;
}

void CirclePS(out float4 color : COLOR0, in HlVSOutput IN)
{
	float lum = 0;
	float3 tPos = IN.rawPos - WorldPos;
	float distFromCenter = length(tPos);
	float sgnDistFromEdge = distFromCenter - (HlSize - BlurredEdge);
	float distFromEdge = abs(sgnDistFromEdge);

	if (Border)
	{
		lum = saturate(1 - distFromEdge / BlurredEdge);
		float distFromInnerEdge = max(distFromCenter - (InnerHlSize - BlurredEdge), 0);
		float lum2 = saturate(1 - distFromInnerEdge / BlurredEdge);
		lum = max(lum, lum2);
		color = IN.hlColor * lum;
	}
	else
	{
		float size = HlSize;
		if (InnerHlSize > 0)
			size = InnerHlSize;
		if (distFromCenter < InnerHlSize)
			color = IN.hlColor;
		else
			color = IN.color;

		//lum = 1 - saturate(sgnDistFromEdge / (BlurredEdge));
		lum = saturate((size - distFromCenter) / size);
		lum = pow(lum, 0.75f);
		color *= lum;
	}

	color.a = 0;
    color *= SongFade;
}

technique Arrow
{
    pass
    {
        VertexShader = compile vs_5_0 HlVS();
        PixelShader  = compile ps_5_0 ArrowPS();
    }
}

technique Circle
{
	pass
	{
		VertexShader = compile vs_5_0 HlVS();
		PixelShader  = compile ps_5_0 CirclePS();
	}
}
